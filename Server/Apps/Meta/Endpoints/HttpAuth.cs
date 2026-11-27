using System;
using System.Globalization;
using System.Threading.Tasks;
using LiteProtocol.MetaWire.Core;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Server.Apps.Meta.Auth;
using Server.Apps.Meta.Ops;
using Server.Features.Contracts.Auth;
using MetaOps = Server.Apps.Meta.Ops.Ops;

namespace Server.Apps.Meta.Endpoints
{
    internal static class HttpAuth
    {
        private const int PlayerRateLimitKeyCapacity = 4096;
        private static readonly object ValidatedClaimsKey = new object();

        public static string ReadBearer(HttpContext context)
        {
            string header = context.Request.Headers["Authorization"];
            const string prefix = "Bearer ";
            if (string.IsNullOrEmpty(header) || header.Length <= prefix.Length
                || !header.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
                return null;
            return header.Substring(prefix.Length).Trim();
        }

        /// <summary>玩家令牌校验成功返回 null；拒绝时只回显拒绝分类，不回显凭据。</summary>
        public static IResult TryValidateToken(HttpContext context, AccessTokenService tokens,
            out AccessTokenFormat.Claims claims)
        {
            if (context.Items.TryGetValue(ValidatedClaimsKey, out object cached)
                && cached is AccessTokenFormat.Claims validated)
            {
                claims = validated;
                return null;
            }
            AccessTokenFormat.Rejection rejection = tokens.Validate(ReadBearer(context), out claims);
            if (rejection == AccessTokenFormat.Rejection.None) return null;
            return MetaResults.Error(StatusCodes.Status401Unauthorized,
                AuthErrorCodes.Unauthorized, AuthErrorCodes.MessageKeyUnauthorized, rejection.ToString());
        }

        /// <summary>在已鉴权玩家端点前挂载按账号限流中间件；<see cref="MetaConfig.PlayerRequestsPerMinute"/> 为 0 时关闭。</summary>
        public static void UsePlayerAccountRateLimit(WebApplication app)
        {
            MetaConfig effective = app.Services.GetRequiredService<IOptions<MetaConfig>>().Value;
            if (effective.PlayerRequestsPerMinute <= 0) return;

            AccessTokenService tokens = app.Services.GetService<AccessTokenService>();
            if (tokens == null) return;

            var limiter = new FixedWindowRateLimiter(effective.PlayerRequestsPerMinute, windowMs: 60_000,
                capacity: PlayerRateLimitKeyCapacity, nowMs: () => Environment.TickCount64);
            app.Services.GetRequiredService<MetaOps>().RegisterRateLimiter("player_account", limiter);

            app.Use(async (context, next) =>
            {
                if (IsPlayerRateLimitedPath(context.Request.Path.Value)
                    && tokens.Validate(ReadBearer(context), out AccessTokenFormat.Claims claims) == AccessTokenFormat.Rejection.None)
                {
                    context.Items[ValidatedClaimsKey] = claims;
                    if (!await TryEnforceRateLimitAsync(context, limiter, claims.AccountId)) return;
                }
                await next();
            });
        }

        /// <summary>IP 限流与按账号限流共用：尝试扣减许可，超限时写 429 + Retry-After。</summary>
        public static async Task<bool> TryEnforceRateLimitAsync(HttpContext context, FixedWindowRateLimiter limiter, string key)
        {
            if (limiter.TryAcquire(key, out long retryAfterMs)) return true;
            context.Response.Headers.RetryAfter =
                ((retryAfterMs + 999) / 1000).ToString(CultureInfo.InvariantCulture);
            await MetaResults.WriteAsync(context,
                MetaResults.Error(AuthErrorCodes.RateLimited, AuthErrorCodes.MessageKeyRateLimited),
                StatusCodes.Status429TooManyRequests);
            return false;
        }

        private static bool IsPlayerRateLimitedPath(string path)
        {
            if (string.IsNullOrEmpty(path)) return false;
            return string.Equals(path, MetaWireEndpoints.JoinTicket, StringComparison.Ordinal)
                || string.Equals(path, MetaWireEndpoints.CreateRoom, StringComparison.Ordinal)
                || string.Equals(path, MetaWireEndpoints.RoomsPublic, StringComparison.Ordinal)
                || string.Equals(path, MetaWireEndpoints.Matches, StringComparison.Ordinal)
                || path.StartsWith("/matchmaking/", StringComparison.Ordinal);
        }
    }
}
