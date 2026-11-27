using LiteGame.Business.Account.Login.Logic.Contracts;
using LiteFramework.Core.Serialization;
using System;
using System.Threading;
using Cysharp.Threading.Tasks;
using LiteFramework;
using LiteProtocol.MetaWire.Core;
using LiteProtocol.MetaWire.Login;
namespace LiteGame.Business.Account.Login.Logic.Http
{
    /// <summary>账号登录 HTTP 适配；请求上限与响应校验均来自共享契约。</summary>
    public sealed class AccountMetaClient : IAccountMetaClient
    {
        private readonly MetaHttpClient _http;
        private readonly AccountJson _json;
        private readonly Func<string> _requestId;
        private readonly string _inviteCode;
        public AccountMetaClient(MetaHttpClient http, IJsonCodec codec, Func<string> requestId = null, string inviteCode = null)
        {
            _http = http ?? throw new ArgumentNullException(nameof(http));
            _json = new AccountJson(codec);
            _requestId = requestId ?? (() => Guid.NewGuid().ToString("N"));
            _inviteCode = inviteCode;
        }
        public UniTask<MetaCall<GuestLoginInfo>> GuestLoginAsync(string deviceId, CancellationToken ct = default)
        {
            string body = _json.BuildGuestLoginRequest(_requestId(), deviceId, _inviteCode);
            return _http.SendAsync("POST", MetaWireEndpoints.GuestLogin, body, null, _json.ParseGuestLogin, ct);
        }
    }
}
