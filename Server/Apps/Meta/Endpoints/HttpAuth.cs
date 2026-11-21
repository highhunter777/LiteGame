using System;
using Microsoft.AspNetCore.Http;
using Server.Apps.Meta.Auth;
using Server.Features.Contracts.Auth;

namespace Server.Apps.Meta.Endpoints
{
    internal static class HttpAuth
    {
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
            AccessTokenFormat.Rejection rejection = tokens.Validate(ReadBearer(context), out claims);
            if (rejection == AccessTokenFormat.Rejection.None) return null;
            return MetaResults.Error(StatusCodes.Status401Unauthorized,
                AuthErrorCodes.Unauthorized, AuthErrorCodes.MessageKeyUnauthorized, rejection.ToString());
        }
    }
}
