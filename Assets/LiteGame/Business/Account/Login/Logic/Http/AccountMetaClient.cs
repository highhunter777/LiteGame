using System;
using System.Threading;
using Cysharp.Threading.Tasks;
using LiteFramework.Core.Serialization;
using LiteGame.Business.Account.Login.Logic.Contracts;
using LiteProtocol.MetaWire.Core;
using LiteProtocol.MetaWire.Login;

namespace LiteGame.Business.Account.Login.Logic.Http
{
    /// <summary>账号登录 HTTP 适配与契约编解码；请求上限与响应校验均来自共享契约。</summary>
    public sealed class AccountMetaClient : IAccountMetaClient
    {
        private readonly MetaHttpClient _http;
        private readonly IJsonCodec _codec;
        private readonly Func<string> _requestId;
        private readonly string _inviteCode;

        public AccountMetaClient(MetaHttpClient http, IJsonCodec codec, Func<string> requestId = null, string inviteCode = null)
        {
            _http = http ?? throw new ArgumentNullException(nameof(http));
            _codec = codec ?? throw new ArgumentNullException(nameof(codec));
            _requestId = requestId ?? (() => Guid.NewGuid().ToString("N"));
            _inviteCode = inviteCode;
        }

        public UniTask<MetaCall<GuestLoginInfo>> GuestLoginAsync(string deviceId, CancellationToken ct = default)
        {
            string body = _codec.Serialize(new GuestLoginRequest
            {
                RequestId = _requestId() ?? "",
                DeviceId = MetaWireLimits.TrimUtf8(deviceId, MetaWireLimits.ShortIdBytes),
                InviteCode = string.IsNullOrEmpty(_inviteCode) ? null : _inviteCode,
            });
            return _http.SendAsync("POST", MetaWireEndpoints.GuestLogin, body, null, ParseGuestLogin, ct);
        }

        private MetaCall<GuestLoginInfo> ParseGuestLogin(string body)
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
