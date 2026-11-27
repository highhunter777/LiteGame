using LiteProtocol.MetaWire.Core;
using LiteProtocol.MetaWire.Matchmaking;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Server.Apps.Meta.Auth;
using Server.Apps.Meta.Endpoints;
using Server.Features.Contracts.Auth;
using Server.Features.Contracts.Matchmaking;

namespace Server.Apps.Meta.Matchmaking.Http
{
    /// <summary>
    /// 匹配小队与匹配队列 HTTP 端点（玩家 Bearer 鉴权，复用 Lobby 签票与容量治理）。
    /// </summary>
    internal static class MatchmakingEndpoints
    {
        public static void Map(WebApplication app)
        {
            app.MapPost(MetaWireEndpoints.PartyCreate, async (HttpContext context) =>
            {
                if (!TryResolve(context, out MatchmakingService svc, out AccessTokenFormat.Claims claims, out IResult fail))
                    return fail;
                CreatePartyRequest req = await MetaResults.TryReadJsonAsync<CreatePartyRequest>(context);
                if (req == null) return Invalid();
                return ToResult(svc.CreateParty(claims.AccountId, req.ModeId));
            });

            app.MapPost(MetaWireEndpoints.PartyJoin, async (HttpContext context) =>
            {
                if (!TryResolve(context, out MatchmakingService svc, out AccessTokenFormat.Claims claims, out IResult fail))
                    return fail;
                JoinPartyRequest req = await MetaResults.TryReadJsonAsync<JoinPartyRequest>(context);
                if (req == null) return Invalid();
                return ToResult(svc.JoinParty(claims.AccountId, req.PartyCode));
            });

            app.MapPost(MetaWireEndpoints.PartyLeave, (HttpContext context) =>
            {
                if (!TryResolve(context, out MatchmakingService svc, out AccessTokenFormat.Claims claims, out IResult fail))
                    return fail;
                return ToResult(svc.LeaveParty(claims.AccountId));
            });

            app.MapGet(MetaWireEndpoints.PartyGet, (HttpContext context) =>
            {
                if (!TryResolve(context, out MatchmakingService svc, out AccessTokenFormat.Claims claims, out IResult fail))
                    return fail;
                return ToResult(svc.GetParty(claims.AccountId));
            });

            app.MapPost(MetaWireEndpoints.MatchEnqueue, async (HttpContext context) =>
            {
                if (!TryResolve(context, out MatchmakingService svc, out AccessTokenFormat.Claims claims, out IResult fail))
                    return fail;
                MatchEnqueueRequest req = await MetaResults.TryReadJsonAsync<MatchEnqueueRequest>(context);
                if (req == null) return Invalid();
                return ToResult(await svc.EnqueueAsync(claims.AccountId, req, context.RequestAborted));
            });

            app.MapPost(MetaWireEndpoints.MatchCancel, async (HttpContext context) =>
            {
                if (!TryResolve(context, out MatchmakingService svc, out AccessTokenFormat.Claims claims, out IResult fail))
                    return fail;
                MatchCancelRequest req = await MetaResults.TryReadJsonAsync<MatchCancelRequest>(context);
                return ToResult(svc.Cancel(claims.AccountId, req?.TicketId));
            });

            app.MapGet(MetaWireEndpoints.MatchPoll, (HttpContext context) =>
            {
                if (!TryResolve(context, out MatchmakingService svc, out AccessTokenFormat.Claims claims, out IResult fail))
                    return fail;
                return ToResult(svc.PollStatus(claims.AccountId));
            });
        }

        private static bool TryResolve(HttpContext context, out MatchmakingService svc,
            out AccessTokenFormat.Claims claims, out IResult fail)
        {
            svc = context.RequestServices.GetService<MatchmakingService>();
            AccessTokenService tokens = context.RequestServices.GetService<AccessTokenService>();
            claims = null;
            if (svc == null || tokens == null)
            {
                fail = MetaResults.Error(StatusCodes.Status503ServiceUnavailable,
                    MatchmakingErrorCodes.Disabled, MatchmakingErrorCodes.MessageKeyUnavailable);
                return false;
            }

            IResult denied = HttpAuth.TryValidateToken(context, tokens, out claims);
            if (denied != null)
            {
                fail = denied;
                return false;
            }

            fail = null;
            return true;
        }

        private static IResult ToResult<T>(MatchmakingService.OpResult<T> res) =>
            res.Ok ? MetaResults.Ok(res.Value) : MetaResults.Error(res.StatusCode, res.ErrorCode, res.MessageKey);

        private static IResult Invalid() =>
            MetaResults.InvalidRequest(MatchmakingErrorCodes.InvalidRequest, MatchmakingErrorCodes.MessageKeyInvalidRequest);
    }
}
