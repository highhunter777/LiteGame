using LiteGame.Business.Account.Login.Logic.Contracts;
using System;
using System.Threading;
using Cysharp.Threading.Tasks;
using LiteFramework;
using LiteProtocol.MetaWire.Login;

using LiteFramework.Hosting.Identity;


namespace LiteGame.Business.Account.Login.Logic
{
    /// <summary>root 登录入口：游客登录 + 部署事实；不持令牌。</summary>
    public sealed class MetaLoginService : IMetaConfigFacts
    {


        private readonly IAccountMetaClient _client;
        private readonly Func<string> _deviceId;
        private readonly IdentityContext _identity;

        public MetaLoginService(IAccountMetaClient client, Func<string> deviceId, string serverUrl, IdentityContext identity)
        {
            _client = client;
            _deviceId = deviceId ?? throw new ArgumentNullException(nameof(deviceId));
            _identity = identity ?? throw new ArgumentNullException(nameof(identity));
            ServerUrl = serverUrl ?? string.Empty;
        }

        public bool IsConfigured => _client != null;
        public string ServerUrl { get; }
        public string BuildHash => _identity.Handshake.BuildHash;

        public async UniTask<MetaCall<GuestLoginInfo>> GuestLoginAsync(CancellationToken ct = default)
        {
            if (!IsConfigured)
                return MetaCall<GuestLoginInfo>.Failed(
                    MetaFailure.Rejected(0, "entry.not-configured", "未配置服务器地址（-meta.url）"));
            return await _client.GuestLoginAsync(_deviceId(), ct);
        }
    }
}
