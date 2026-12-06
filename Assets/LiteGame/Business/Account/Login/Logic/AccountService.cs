using System;
using System.Threading;
using Cysharp.Threading.Tasks;
using LiteFramework.Core.Event;
using LiteFramework.Core.Scope;
using LiteGame.Business.Account.Login.Logic.Contracts;
using LiteProtocol.MetaWire.Login;

namespace LiteGame.Business.Account.Login.Logic
{
    /// <summary>账号域与登录入口：登录开、登出/401/宿主关闭关；持有每代账户会话与作用域，状态变化经领域事件广播。</summary>
    public sealed class AccountService : IAccountService, IAccountLogin
    {
        private readonly ClientScope _rootScope;
        private readonly MetaLoginService _login;
        private readonly IEventBus _events;

        private ClientScope _scope;
        private Session _account;
        private long _loginRequest;
        private bool _revoked;
        private bool _disposed;

        public AccountService(ClientScope rootScope, MetaLoginService login = null, IEventBus events = null)
        {
            _rootScope = rootScope ?? throw new ArgumentNullException(nameof(rootScope));
            _login = login;
            _events = events;
        }

        public bool IsConfigured => _login == null || _login.IsConfigured;
        public bool IsOpen => _scope != null && !_revoked;
        public string AccountId => _account?.AccountId ?? string.Empty;
        public string ServerUrl => _login?.ServerUrl ?? string.Empty;
        public string Version => _login?.BuildHash ?? string.Empty;
        public ClientScope Scope => _scope;

        public async UniTask<MetaCall<bool>> GuestLoginAsync(CancellationToken ct = default)
        {
            if (_login == null || !IsConfigured) return MetaCall<bool>.Fail("entry.not-configured");
            long request = ++_loginRequest;
            MetaCall<GuestLoginInfo> call = await _login.GuestLoginAsync(ct);
            ct.ThrowIfCancellationRequested();
            if (request != _loginRequest) return MetaCall<bool>.Fail("entry.login-superseded");
            if (!call.Ok) return MetaCall<bool>.Failed(call.Failure);
            Open(call.Value.AccountId, call.Value.AccessToken);
            return MetaCall<bool>.OkResult(true);
        }

        public async UniTask<MetaCall<T>> ExecuteAuthorizedAsync<T>(
            Func<string, CancellationToken, UniTask<MetaCall<T>>> request, CancellationToken ct)
        {
            if (request == null) throw new ArgumentNullException(nameof(request));

            Session account = _account;
            if (!IsOpen || account == null || !account.TryGetAccessToken(out string token))
                return NotLoggedIn<T>();

            ct.ThrowIfCancellationRequested();
            MetaCall<T> call = await request(token, ct);
            ct.ThrowIfCancellationRequested();
            if (!ReferenceEquals(_account, account) || !account.IsLoggedIn) return NotLoggedIn<T>();

            account.ObserveFailure(call.Failure);
            return call;
        }

        private static MetaCall<T> NotLoggedIn<T>()
            => MetaCall<T>.Failed(MetaFailure.Rejected(0, "entry.not-logged-in", "未登录"));

        public void Open(string accountId, string accessToken)
        {
            if (accountId == null) throw new ArgumentNullException(nameof(accountId));
            if (_disposed) throw new ObjectDisposedException(nameof(AccountService));
            Close(AccountCloseReason.Relogin);

            ClientScope scope = _rootScope.CreateChild("Account");
            try
            {
                var account = new Session(accountId, accessToken, _events);
                _scope = scope;
                _account = account;
                _revoked = false;
            }
            catch
            {
                scope.Dispose();
                throw;
            }

            PublishDomain(new AccountOpenedEvent(accountId));
        }

        public void Revoke(AccountCloseReason reason)
        {
            if (_revoked) return;
            _revoked = true;
            string accountId = _account?.AccountId;
            _account?.Logout(reason.ToString());
            if (accountId != null) PublishDomain(new AccountRevokedEvent(accountId, reason));
        }

        public void Close(AccountCloseReason reason)
        {
            ClientScope scope = _scope;
            Session account = _account;
            string accountId = account?.AccountId;
            _scope = null;
            _account = null;
            _revoked = false;

            try
            {
                account?.Logout(reason.ToString());
            }
            finally
            {
                scope?.Dispose();
            }

            if (accountId != null) PublishDomain(new AccountClosedEvent(accountId, reason));
        }

        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true;
            Close(AccountCloseReason.Shutdown);
        }

        private void PublishDomain<T>(T evt) where T : class
        {
            if (_events != null && !_events.IsDisposed) _events.Publish(evt);
        }

        private sealed class Session
        {
            private readonly IEventBus _events;
            private string _token;

            public Session(string accountId, string accessToken, IEventBus events)
            {
                AccountId = accountId ?? throw new ArgumentNullException(nameof(accountId));
                _token = accessToken;
                _events = events;
            }

            public string AccountId { get; }
            public bool IsLoggedIn => _token != null;
            public bool TryGetAccessToken(out string token) { token = _token; return token != null; }
            public void Logout(string reason) => _token = null;

            public void ObserveFailure(MetaFailure failure)
            {
                if (_events == null || _events.IsDisposed || failure == null || !failure.IsAuthLost || !IsLoggedIn) return;
                _events.Publish(new AccountAuthLostEvent(AccountId, "meta." + failure.Reason));
            }
        }
    }
}
