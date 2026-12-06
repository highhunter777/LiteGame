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
    /// Lobby HTTP 入口（《Meta 服务专项设计》§7、《上云测试专项设计》§2）：实例注册/心跳、 Join Ticket 签发、自定义等候房间、房间状态投影查询。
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

            // 创建房间（直签票据路径，供自动化/测试房使用；常规自定义等候房间走 CustomRoom* 端点）。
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

                return await ProjectRoomsAsync(requests, null, context.RequestAborted);
            });

            // 玩家可见的实例 + 自定义等候房间投影。
            app.MapGet(MetaWireEndpoints.RoomsPublic, async (HttpContext context) =>
            {
                ILobbyRequests requests = context.RequestServices.GetService<ILobbyRequests>();
                AccessTokenService tokens = context.RequestServices.GetService<AccessTokenService>();
                if (requests == null || tokens == null) return Disabled();

                IResult denied = HttpAuth.TryValidateToken(context, tokens, out AccessTokenFormat.Claims claims);
                if (denied != null) return denied;
                _ = claims;

                CustomRoomService customRooms = context.RequestServices.GetService<CustomRoomService>();
                return await ProjectRoomsAsync(requests, customRooms, context.RequestAborted);
            });

            app.MapPost(MetaWireEndpoints.CustomRoomCreate, async (HttpContext context) =>
            {
                CustomRoomService customRooms = context.RequestServices.GetService<CustomRoomService>();
                AccessTokenService tokens = context.RequestServices.GetService<AccessTokenService>();
                if (customRooms == null || tokens == null) return Disabled();

                IResult denied = HttpAuth.TryValidateToken(context, tokens, out AccessTokenFormat.Claims claims);
                if (denied != null) return denied;

                CreateRoomRequest request = await MetaResults.TryReadJsonAsync<CreateRoomRequest>(context);
                if (request == null)
                    return MetaResults.InvalidRequest(LobbyErrorCodes.InvalidRequest, LobbyErrorCodes.MessageKeyInvalidRequest);

                CustomRoomService.OpResult<CustomRoomView> result = customRooms.Create(claims.AccountId, request);
                if (result.Ok)
                    context.RequestServices.GetRequiredService<MetaOps>().CountRoomCreated();
                return CustomRoomResult(result);
            });

            app.MapPost(MetaWireEndpoints.CustomRoomJoin, async (HttpContext context) =>
            {
                CustomRoomService customRooms = context.RequestServices.GetService<CustomRoomService>();
                AccessTokenService tokens = context.RequestServices.GetService<AccessTokenService>();
                if (customRooms == null || tokens == null) return Disabled();

                IResult denied = HttpAuth.TryValidateToken(context, tokens, out AccessTokenFormat.Claims claims);
                if (denied != null) return denied;

                CustomRoomJoinRequest request = await MetaResults.TryReadJsonAsync<CustomRoomJoinRequest>(context);
                if (request == null)
                    return MetaResults.InvalidRequest(LobbyErrorCodes.InvalidRequest, LobbyErrorCodes.MessageKeyInvalidRequest);

                return CustomRoomResult(customRooms.Join(claims.AccountId, request));
            });

            app.MapPost(MetaWireEndpoints.CustomRoomLeave, (HttpContext context) =>
            {
                CustomRoomService customRooms = context.RequestServices.GetService<CustomRoomService>();
                AccessTokenService tokens = context.RequestServices.GetService<AccessTokenService>();
                if (customRooms == null || tokens == null) return Disabled();

                IResult denied = HttpAuth.TryValidateToken(context, tokens, out AccessTokenFormat.Claims claims);
                if (denied != null) return denied;

                customRooms.Leave(claims.AccountId);
                return Results.NoContent();
            });

            app.MapGet(MetaWireEndpoints.CustomRoomCurrent, (HttpContext context) =>
            {
                CustomRoomService customRooms = context.RequestServices.GetService<CustomRoomService>();
                AccessTokenService tokens = context.RequestServices.GetService<AccessTokenService>();
                if (customRooms == null || tokens == null) return Disabled();

                IResult denied = HttpAuth.TryValidateToken(context, tokens, out AccessTokenFormat.Claims claims);
                if (denied != null) return denied;

                return CustomRoomResult(customRooms.GetCurrent(claims.AccountId));
            });

            app.MapPost(MetaWireEndpoints.CustomRoomStart, async (HttpContext context) =>
            {
                CustomRoomService customRooms = context.RequestServices.GetService<CustomRoomService>();
                AccessTokenService tokens = context.RequestServices.GetService<AccessTokenService>();
                if (customRooms == null || tokens == null) return Disabled();

                IResult denied = HttpAuth.TryValidateToken(context, tokens, out AccessTokenFormat.Claims claims);
                if (denied != null) return denied;

                CustomRoomStartRequest request = await MetaResults.TryReadJsonAsync<CustomRoomStartRequest>(context);
                if (request == null)
                    return MetaResults.InvalidRequest(LobbyErrorCodes.InvalidRequest, LobbyErrorCodes.MessageKeyInvalidRequest);

                CustomRoomService.OpResult<CustomRoomView> result = await customRooms.StartAsync(
                    claims.AccountId, request, context.RequestAborted);
                if (result.Ok)
                    context.RequestServices.GetRequiredService<MetaOps>().CountTicketIssued();
                return CustomRoomResult(result);
            });
        }

        private static IResult CustomRoomResult(CustomRoomService.OpResult<CustomRoomView> result)
        {
            return result.Ok
                ? MetaResults.Ok(result.Value)
                : MetaResults.Error(result.StatusCode, result.ErrorCode, result.MessageKey);
        }

        private static async Task<IResult> ProjectRoomsAsync(
            ILobbyRequests requests, CustomRoomService customRooms, CancellationToken cancellationToken)
        {
            List<LobbyInstanceView> rooms = await requests.ProjectRoomsAsync(cancellationToken);
            if (rooms == null) return NoCapacity();

            if (customRooms != null)
            {
                List<LobbyRoomEntry> waiting = customRooms.ProjectWaitingRooms();
                if (waiting.Count > 0)
                {
                    rooms.Add(new LobbyInstanceView
                    {
                        InstanceId = CustomRoomService.VirtualInstanceId,
                        Address = "meta",
                        MaxRooms = CustomRoomService.MaxRooms,
                        RoomCount = waiting.Count,
                        MaxPlayers = CustomRoomService.MaxRooms * CustomRoomService.MaxPlayersPerRoom,
                        PlayerCount = CountPlayers(waiting),
                        Rooms = waiting,
                    });
                }
            }
            return MetaResults.Ok(new LobbyRoomsResponse { Rooms = rooms });
        }

        private static int CountPlayers(List<LobbyRoomEntry> items)
        {
            int total = 0;
            for (int i = 0; i < items.Count; i++)
                total += items[i].Players;
            return total;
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
