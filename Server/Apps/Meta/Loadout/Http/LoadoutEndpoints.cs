using System;
using LiteProtocol.MetaWire.Core;
using LiteProtocol.MetaWire.Loadout;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Server.Apps.Meta.Auth;
using Server.Apps.Meta.Endpoints;
using Server.Features.Contracts.Auth;

namespace Server.Apps.Meta.Loadout.Http
{
    /// <summary>配枪方案 HTTP 入口：GET/PUT /v1/loadouts（玩家令牌鉴权 + revision CAS）。</summary>
    internal static class LoadoutEndpoints
    {
        public static void Map(WebApplication app)
        {
            app.MapGet(MetaWireEndpoints.Loadouts, async (HttpContext context) =>
            {
                LoadoutUseCase useCase = context.RequestServices.GetService<LoadoutUseCase>();
                AccessTokenService tokens = context.RequestServices.GetService<AccessTokenService>();
                if (useCase == null || tokens == null) return Disabled();

                IResult denied = HttpAuth.TryValidateToken(context, tokens, out AccessTokenFormat.Claims claims);
                if (denied != null) return denied;

                LoadoutProfileResponse profile = await useCase.GetAsync(claims.AccountId, context.RequestAborted);
                return MetaResults.Ok(profile);
            });

            app.MapPut(MetaWireEndpoints.Loadouts, async (HttpContext context) =>
            {
                LoadoutUseCase useCase = context.RequestServices.GetService<LoadoutUseCase>();
                AccessTokenService tokens = context.RequestServices.GetService<AccessTokenService>();
                if (useCase == null || tokens == null) return Disabled();

                IResult denied = HttpAuth.TryValidateToken(context, tokens, out AccessTokenFormat.Claims claims);
                if (denied != null) return denied;

                SaveLoadoutRequest request = await MetaResults.TryReadJsonAsync<SaveLoadoutRequest>(context);
                if (request == null)
                    return MetaResults.InvalidRequest("LOADOUT_INVALID_REQUEST", "error.loadout.invalid");

                LoadoutSaveResult result = await useCase.SaveAsync(claims.AccountId, request, context.RequestAborted);
                switch (result.Status)
                {
                    case LoadoutSaveStatus.Ok:
                        return MetaResults.Ok(result.Profile);
                    case LoadoutSaveStatus.Invalid:
                        return MetaResults.InvalidRequest("LOADOUT_INVALID_WEAPON", "error.loadout.invalid",
                            result.ErrorField ?? "payload");
                    case LoadoutSaveStatus.RevisionConflict:
                        return MetaResults.Error(StatusCodes.Status409Conflict,
                            "LOADOUT_REVISION_CONFLICT", "error.loadout.conflict");
                    default:
                        throw new InvalidOperationException("Unexpected loadout save status.");
                }
            });
        }

        private static IResult Disabled()
            => MetaResults.Error(StatusCodes.Status503ServiceUnavailable,
                "LOADOUT_UNAVAILABLE", "error.loadout.unavailable");
    }
}
