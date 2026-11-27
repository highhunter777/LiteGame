using LiteGame.Business.Account.Login.Logic.Contracts;
using System;
using LiteFramework.Core.Serialization;
using LiteProtocol.MetaWire.Core;
using LiteProtocol.MetaWire.Login;

namespace LiteGame.Business.Account.Login.Logic.Http
{
    /// <summary>账号登录契约编解码：共享请求形状与响应必填校验。</summary>
    internal sealed class AccountJson
    {
        private readonly IJsonCodec _codec;

        internal AccountJson(IJsonCodec codec)
            => _codec = codec ?? throw new ArgumentNullException(nameof(codec));

        internal string BuildGuestLoginRequest(string requestId, string deviceId, string inviteCode = null)
            => _codec.Serialize(new GuestLoginRequest
            {
                RequestId = requestId ?? "",
                DeviceId = MetaWireLimits.TrimUtf8(deviceId, MetaWireLimits.ShortIdBytes),
                InviteCode = string.IsNullOrEmpty(inviteCode) ? null : inviteCode,
            });

        internal MetaCall<GuestLoginInfo> ParseGuestLogin(string body)
        {
            if (string.IsNullOrEmpty(body)) return MetaCall<GuestLoginInfo>.Failed(MetaFailure.Invalid("响应体为空"));
            if (!_codec.TryDeserialize<GuestLoginInfo>(body, out var value))
                return MetaCall<GuestLoginInfo>.Failed(MetaFailure.Invalid("响应形状不符"));
            string reason = value == null ? "响应为空"
                : string.IsNullOrEmpty(value.AccountId) ? "缺 accountId"
                : string.IsNullOrEmpty(value.AccessToken) ? "缺 accessToken"
                : string.IsNullOrEmpty(value.TokenType) ? "缺 tokenType"
                : value.ExpiresAtMs <= 0 ? "缺 expiresAtMs" : null;
            return reason == null ? MetaCall<GuestLoginInfo>.OkResult(value)
                : MetaCall<GuestLoginInfo>.Failed(MetaFailure.Invalid(reason));
        }
    }
}
