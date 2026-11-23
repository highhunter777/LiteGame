using LiteGame.Business.Account.Login.Logic.Contracts;
using System;
using System.Threading;
using Cysharp.Threading.Tasks;
using LiteFramework.Core.Scope;

namespace LiteGame.Business.Account.Login.Logic
{
    /// <summary>登录域：登录开、登出/401/宿主关闭关；持每账户会话与作用域。</summary>
    public sealed class AccountDomain : IAccountDomain
    {
        private readonly ClientScope _rootScope;

        private readonly IAccountReentry _reentry;
        private readonly Func<IAccountReentry> _reentryProvider;
        private readonly IMetaConfigFacts _facts;

        private ClientScope _scope;
        private AccountSession _account;
        private bool _revoked;
        private bool _disposed;

        public AccountDomain(ClientScope rootScope,
            IMetaConfigFacts facts = null, IAccountReentry reentry = null,
            Func<IAccountReentry> reentryProvider = null)
        {
            _rootScope = rootScope ?? throw new ArgumentNullException(nameof(rootScope));
            _facts = facts;
            _reentry = reentry;
            _reentryProvider = reentryProvider;
        }

        public bool IsConfigured => _facts == null || _facts.IsConfigured;
        public bool IsOpen => _scope != null && !_revoked;
        public string AccountId => _account?.AccountId;
        public ClientScope Scope => _scope;
        public IAccountSessionFacts Account => _account;

        public async UniTask<MetaCall<T>> ExecuteAuthorizedAsync<T>(
            Func<string, CancellationToken, UniTask<MetaCall<T>>> request, CancellationToken ct)
        {
            if (request == null) throw new ArgumentNullException(nameof(request));

            AccountSession account = _account;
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
            if (_disposed) throw new ObjectDisposedException(nameof(AccountDomain));
            Close(AccountCloseReason.Relogin);

            IAccountReentry reentry = ReentryProvider();
            ClientScope scope = _rootScope.CreateChild("Account");
            try
            {
                AccountSession account = new AccountSession(accountId, accessToken, reentry);
                _scope = scope;
                _account = account;
                _revoked = false;
            }
            catch
            {
                scope.Dispose();
                throw;
            }
        }

        public void Revoke(AccountCloseReason reason)
        {
            if (_revoked) return;
            _revoked = true;
            _account?.Logout(reason.ToString());
        }

        public void Close(AccountCloseReason reason)
        {
            ClientScope scope = _scope;
            AccountSession account = _account;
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
        }

        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true;
            Close(AccountCloseReason.Shutdown);
        }

        private IAccountReentry ReentryProvider()
        {
            if (_reentry != null) return _reentry;
            return _reentryProvider?.Invoke();
        }
    }
}
