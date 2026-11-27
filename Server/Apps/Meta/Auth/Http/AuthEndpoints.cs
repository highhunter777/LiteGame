using System;
using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Server.Apps.Meta.Auth;
using Server.Apps.Meta.Endpoints;
using Server.Apps.Meta.Ops;
using Server.Features.Contracts.Auth;

using GuestLoginResponse = LiteProtocol.MetaWire.Login.GuestLoginInfo;
using LiteProtocol.MetaWire.Core;
using MetaOps = Server.Apps.Meta.Ops.Ops;

namespace Server.Apps.Meta.Auth.Http
{
    /// <summary>Auth 首批 HTTP 入口：游客登录。正式错误形状统一为 <see cref="MetaError"/>，
    /// **构造与状态码经 <see cref="MetaResults"/> 单源**（P2：样板不再散在各端点）。</summary>
    internal static class AuthEndpoints
    {
        private const int GuestRateLimitKeyCapacity = 4096;

        /// <summary>在端点前挂载按源 IP 限流；每分钟许可数为 0 时关闭。</summary>
        public static void UseGuestLoginRateLimit(WebApplication app)
        {
            MetaConfig effective = app.Services.GetRequiredService<IOptions<MetaConfig>>().Value;
            if (effective.GuestLoginPerMinute <= 0) return;

            var limiter = new FixedWindowRateLimiter(effective.GuestLoginPerMinute, windowMs: 60_000,
                capacity: GuestRateLimitKeyCapacity, nowMs: () => Environment.TickCount64);
            app.Services.GetRequiredService<MetaOps>().RegisterRateLimiter("guest_ip", limiter);

            app.Use(async (context, next) =>
            {
                if (HttpMethods.IsPost(context.Request.Method)
                    && string.Equals(context.Request.Path.Value, MetaWireEndpoints.GuestLogin, StringComparison.Ordinal))
                {
                    string key = context.Connection.RemoteIpAddress?.ToString() ?? "unknown";
                    if (!await HttpAuth.TryEnforceRateLimitAsync(context, limiter, key)) return;
                }
                await next();
            });
        }

        public static void Map(WebApplication app)
        {
            app.MapPost(MetaWireEndpoints.GuestLogin, async (HttpContext context) =>
            {
                GuestLoginUseCase useCase = context.RequestServices.GetService<GuestLoginUseCase>();
                if (useCase == null)
                {
                    // 功能关闭分两因（客户端处置不同）：已配签名密钥但存储缺席（等存储恢复）
                    // vs 未配签名密钥（这一功能根本没开）。
                    bool authConfigured = context.RequestServices.GetService<AccessTokenService>() != null;
                    return MetaResults.Disabled(
                        authConfigured ? AuthErrorCodes.StoreUnavailable : AuthErrorCodes.AuthDisabled,
                        AuthErrorCodes.MessageKeyUnavailable);
                }

                // 解析收口：坏 JSON / 非 JSON content-type / 形状解码失败 → null（400），不 500
                GuestLoginCommand command = await MetaResults.TryReadJsonAsync<GuestLoginCommand>(context);
                if (command == null)
                {
                    return MetaResults.InvalidRequest(
                        AuthErrorCodes.InvalidRequest, AuthErrorCodes.MessageKeyInvalidRequest);
                }

                string expectedInvite = context.RequestServices.GetService<IOptions<MetaConfig>>()?.Value?.InviteCode;
                if (!string.IsNullOrEmpty(expectedInvite))
                {
                    string supplied = !string.IsNullOrEmpty(command.InviteCode)
                        ? command.InviteCode
                        : context.Request.Headers["X-Invite-Code"].ToString();
                    if (!InviteMatches(expectedInvite, supplied))
                    {
                        return MetaResults.Error(
                            StatusCodes.Status403Forbidden,
                            AuthErrorCodes.InvalidInviteCode,
                            AuthErrorCodes.MessageKeyInvalidInviteCode);
                    }
                }

                GuestLoginUseCase.Result result = await useCase.ExecuteAsync(command, context.RequestAborted);
                switch (result)
                {
                    case GuestLoginUseCase.Result.Accepted accepted:
                        return MetaResults.Ok(new GuestLoginResponse
                        {
                            AccountId = accepted.AccountId,
                            AccessToken = accepted.AccessToken,
                            TokenType = "Bearer",
                            ExpiresAtMs = accepted.ExpiresAtMs,
                        });
                    case GuestLoginUseCase.Result.Rejected rejected:
                        return MetaResults.InvalidRequest(rejected.ErrorCode, rejected.MessageKey);
                    default:
                        // StoreUnavailable 与理论兜底同形：503 不可用（重试安全——登录幂等）
                        return MetaResults.Disabled(
                            AuthErrorCodes.StoreUnavailable, AuthErrorCodes.MessageKeyUnavailable);
                }
            });
        }

        private static bool InviteMatches(string expected, string supplied)
        {
            if (string.IsNullOrEmpty(supplied)) return false;
            byte[] a = Encoding.UTF8.GetBytes(expected);
            byte[] b = Encoding.UTF8.GetBytes(supplied);
            return a.Length == b.Length && CryptographicOperations.FixedTimeEquals(a, b);
        }
    }
}
