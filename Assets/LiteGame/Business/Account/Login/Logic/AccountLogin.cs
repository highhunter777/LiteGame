using LiteGame.Business.Account.Login.Logic.Contracts;
using System;
using System.Threading;
using Cysharp.Threading.Tasks;
using LiteProtocol.MetaWire.Login;
namespace LiteGame.Business.Account.Login.Logic
{
    /// <summary>账号登录用例：登录成功且请求仍有效后才发布账号域。</summary>
    public sealed class AccountLogin : IAccountLogin
    {
        private readonly IAccountDomain _domain;
        private readonly MetaLoginService _login;
        private long _request;
        public AccountLogin(IAccountDomain domain, MetaLoginService login)
        { _domain = domain ?? throw new ArgumentNullException(nameof(domain)); _login = login ?? throw new ArgumentNullException(nameof(login)); }
        public bool IsConfigured => _login.IsConfigured;
        public string AccountId => _domain.AccountId ?? string.Empty;
        public string ServerUrl => _login.ServerUrl;
        public string Version => _login.BuildHash;
        public async UniTask<MetaResult<bool>> GuestLoginAsync(CancellationToken ct = default)
        {
            if (!IsConfigured) return MetaResult<bool>.Fail("entry.not-configured");
            long request = ++_request;
            MetaCall<GuestLoginInfo> call = await _login.GuestLoginAsync(ct);
            ct.ThrowIfCancellationRequested();
            if (request != _request) return MetaResult<bool>.Fail("entry.login-superseded");
            if (!call.Ok) return MetaResult<bool>.Fail(MetaFailure.GetReason(call.Failure));
            _domain.Open(call.Value.AccountId, call.Value.AccessToken);
            return MetaResult<bool>.Success(true);
        }
    }
}
