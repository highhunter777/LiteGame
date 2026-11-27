using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Server.Features.Contracts.Auth;
using Server.Features.Contracts.Lobby;
using Server.Apps.Meta.Auth;
using Server.Apps.Meta.Lobby;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

using InstanceRegisterResponse = LiteProtocol.MetaWire.Instance.InstanceRegisterResponse;
using JoinTicketResponse = LiteProtocol.MetaWire.Join.JoinTicketInfo;
using LobbyRoomsResponse = LiteProtocol.MetaWire.Lobby.RoomsResponse;

using LiteProtocol.MetaWire.Core;
using LiteProtocol.MetaWire.Lobby;
using Server.Apps.Meta.Ops;
using MetaOps = Server.Apps.Meta.Ops.Ops;
using Server.Apps.Meta.Endpoints;

namespace Server.Apps.Meta.Lobby.Http
{
    /// <summary>
    /// Lobby HTTP 入口（《Meta 服务专项设计》§7、《上云测试专项设计》§2）：实例注册/心跳、 Join Ticket 签发、房间状态投影查询。
    /// </summary>
    internal static class LobbyEndpoints
    {
        public static void Map(WebApplication app)
        {
            app.MapPost(MetaWireEndpoints.InstanceRegister, async (HttpContext context) =>
            {
                IInstanceRegistration registration = context.RequestServices.GetService<IInstanceRegistration>();
                if (registration == null) return Disabled();

                MetaConfig meta = context.RequestServices.GetRequiredService<IOptions<MetaConfig>>().Value;
                if (!InstanceKeyAuth.Matches(HttpAuth.ReadBearer(context), meta.LobbyInstanceKeyBase64))
                    return InstanceUnauthorized();

                InstanceRegisterCommand command = await MetaResults.TryReadJsonAsync<InstanceRegisterCommand>(context);
                InstanceRegistrationReply reply = await registration.RegisterAsync(command, context.RequestAborted);
                switch (reply.Status)
                {
                    case InstanceRegistrationStatus.Accepted:
                        return MetaResults.Ok(new InstanceRegisterResponse
                        {
                            HeartbeatTtlMs = reply.HeartbeatTtlMs,
                        });
                    case InstanceRegistrationStatus.RegistryFull:
                        return MetaResults.Error(StatusCodes.Status503ServiceUnavailable,
                            LobbyErrorCodes.RegistryFull, LobbyErrorCodes.MessageKeyUnavailable);
                    case InstanceRegistrationStatus.Unavailable:
                        return NoCapacity();
                    case InstanceRegistrationStatus.Invalid:
                        // 字段错误回显**字段名**（非敏感）帮助部署排障；不回显字段值
                        return MetaResults.InvalidRequest(
                            LobbyErrorCodes.InvalidRequest, LobbyErrorCodes.MessageKeyInvalidRequest,
                            reply.Reason ?? "payload");
                    default:
                        throw new InvalidOperationException("Unexpected instance registration status.");
                }
            });

            app.MapPost(MetaWireEndpoints.JoinTicket, async (HttpContext context) =>
            {
                ILobbyRequests requests = context.RequestServices.GetService<ILobbyRequests>();
                AccessTokenService tokens = context.RequestServices.GetService<AccessTokenService>();
                if (requests == null || tokens == null) return Disabled();

                IResult denied = HttpAuth.TryValidateToken(context, tokens, out AccessTokenFormat.Claims claims);
                if (denied != null) return denied;

                JoinTicketCommand command = await MetaResults.TryReadJsonAsync<JoinTicketCommand>(context);
                if (command == null)
                {
                    return MetaResults.InvalidRequest(
                        LobbyErrorCodes.InvalidRequest, LobbyErrorCodes.MessageKeyInvalidRequest);
                }

                JoinTicketIssueUseCase.Result result = await requests.IssueAsync(claims.AccountId, command, context.RequestAborted);
                return TicketIssueResult(result, () =>
                    context.RequestServices.GetRequiredService<MetaOps>().CountTicketIssued());
            });

            // 创建房间（房主开局批）：服务端出唯一新号并按它签发进房票据——客户端不发明房号
            // （响应形状 = join-ticket 同款；房间实体随首入座者物化，开房者=房主）。
            app.MapPost(MetaWireEndpoints.CreateRoom, async (HttpContext context) =>
            {
                ILobbyRequests requests = context.RequestServices.GetService<ILobbyRequests>();
                AccessTokenService tokens = context.RequestServices.GetService<AccessTokenService>();
                if (requests == null || tokens == null) return Disabled();

                IResult denied = HttpAuth.TryValidateToken(context, tokens, out AccessTokenFormat.Claims claims);
                if (denied != null) return denied;

                CreateRoomCommand command = await MetaResults.TryReadJsonAsync<CreateRoomCommand>(context);
                if (command == null)
                {
                    return MetaResults.InvalidRequest(
                        LobbyErrorCodes.InvalidRequest, LobbyErrorCodes.MessageKeyInvalidRequest);
                }

                JoinTicketIssueUseCase.Result result = await requests.CreateAsync(claims.AccountId, command, context.RequestAborted);
                return TicketIssueResult(result, () =>
                    context.RequestServices.GetRequiredService<MetaOps>().CountRoomCreated());
            });

            app.MapGet(MetaWireEndpoints.RoomsAll, async (HttpContext context) =>
            {
                ILobbyRequests requests = context.RequestServices.GetService<ILobbyRequests>();
                if (requests == null) return Disabled();

                MetaConfig meta = context.RequestServices.GetRequiredService<IOptions<MetaConfig>>().Value;
                if (!InstanceKeyAuth.Matches(HttpAuth.ReadBearer(context), meta.LobbyInstanceKeyBase64)) return InstanceUnauthorized();

                return await ProjectRoomsAsync(requests, context.RequestAborted);
            });

            // 房间列表批：**玩家可见**的实例+房间明细投影（Bearer = 玩家访问令牌——与票据签发同凭据类别； 客户端据此发现"哪台服务器有哪些房间在等待"，挑 roomId → 换票 → 进房）。
            app.MapGet(MetaWireEndpoints.RoomsPublic, async (HttpContext context) =>
            {
                ILobbyRequests requests = context.RequestServices.GetService<ILobbyRequests>();
                AccessTokenService tokens = context.RequestServices.GetService<AccessTokenService>();
                if (requests == null || tokens == null) return Disabled();

                IResult denied = HttpAuth.TryValidateToken(context, tokens, out AccessTokenFormat.Claims claims);
                if (denied != null) return denied;
                _ = claims;                                  // 鉴权即用（不按账号维度过滤——实例/房间不含个人数据）

                return await ProjectRoomsAsync(requests, context.RequestAborted);
            });
        }

        private static async Task<IResult> ProjectRoomsAsync(ILobbyRequests requests, CancellationToken cancellationToken)
        {
            List<LobbyInstanceView> rooms = await requests.ProjectRoomsAsync(cancellationToken);
            return rooms == null ? NoCapacity() : MetaResults.Ok(new LobbyRoomsResponse { Rooms = rooms });
        }

        /// <summary>
        /// 签发类端点的结果映射（join-ticket / create-room 共用——两处同为"按号签发"语义，映射必须 一致，单源防漂移）：Accepted → 票据响应（先触发调用方计数）。
        /// </summary>
        private static IResult TicketIssueResult(JoinTicketIssueUseCase.Result result, Action onAccepted)
        {
            switch (result)
            {
                case JoinTicketIssueUseCase.Result.Accepted accepted:
                    onAccepted();
                    return MetaResults.Ok(new JoinTicketResponse
                    {
                        InstanceId = accepted.InstanceId,
                        Address = accepted.Address,
                        RoomId = accepted.RoomId,
                        Ticket = accepted.Ticket,
                        ExpiresAtMs = accepted.ExpiresAtMs,
                    });
                case JoinTicketIssueUseCase.Result.Rejected rejected:
                    // 版本不符 409 / 越权（测试房口令）403 / 其余 400——三者处置不同，不合并
                    int status = rejected.ErrorCode == LobbyErrorCodes.VersionMismatch
                        ? StatusCodes.Status409Conflict
                        : rejected.ErrorCode == LobbyErrorCodes.Forbidden
                            ? StatusCodes.Status403Forbidden
                            : StatusCodes.Status400BadRequest;
                    return MetaResults.Error(status, rejected.ErrorCode, rejected.MessageKey);
                default:
                    return NoCapacity();
            }
        }

        private static IResult NoCapacity()
        {
            return MetaResults.Error(StatusCodes.Status503ServiceUnavailable,
                LobbyErrorCodes.NoCapacity, LobbyErrorCodes.MessageKeyUnavailable);
        }

        /// <summary>功能未配置（服务缺席）——稳定 503，不回退假数据（§10）。</summary>
        private static IResult Disabled()
        {
            return MetaResults.Disabled(LobbyErrorCodes.Disabled, LobbyErrorCodes.MessageKeyUnavailable);
        }

        private static IResult InstanceUnauthorized()
        {
            return MetaResults.InstanceUnauthorized(
                LobbyErrorCodes.InstanceUnauthorized, LobbyErrorCodes.MessageKeyUnauthorized);
        }
    }
}
