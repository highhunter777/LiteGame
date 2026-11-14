using System;
using LiteFramework;
using LiteGame.Modules.Meta.Abstractions;
using LiteGame.Modules.Meta.Abstractions.Account;

namespace LiteGame.Modules.Meta.Client.Account
{
    /// <summary>登录域：登录开、登出/401/宿主关闭关；持每账户会话与作用域。</summary>
    public sealed class AccountDomain : IAccountDomain
    {
        private readonly ClientScope _rootScope;
        private readonly IdentityContext _identity;
        private readonly IMetaClient _client;
        private readonly IAccountReentry _reentry;
        private readonly Func<IAccountReentry> _reentryProvider;
        private readonly string _template;
        private readonly string _gmKey;
        private readonly IMetaConfigFacts _facts;

        private ClientScope _scope;
        private IMetaAccountSession _account;
        private bool _revoked;
        private bool _disposed;

        public AccountDomain(ClientScope rootScope, IdentityContext identity,
            IMetaClient client = null, IMetaConfigFacts facts = null,
            IAccountReentry reentry = null, string template = null, string gmKey = null,
            Func<IAccountReentry> reentryProvider = null)
        {
            _rootScope = rootScope ?? throw new ArgumentNullException(nameof(rootScope));
            _identity = identity ?? throw new ArgumentNullException(nameof(identity));
            _client = client;
            _facts = facts;
            _reentry = reentry;
            _reentryProvider = reentryProvider;
            _template = template ?? string.Empty;
            _gmKey = gmKey ?? string.Empty;
        }

        public bool IsConfigured => _facts == null || _facts.IsConfigured;
        public bool IsOpen => _scope != null && !_revoked;
        public string AccountId => _account?.AccountId;
        public ClientScope Scope => _scope;
        public IMetaAccountSession Account => _account;

        public void Open(string accountId, string accessToken)
        {
            if (accountId == null) throw new ArgumentNullException(nameof(accountId));
            if (_disposed) throw new ObjectDisposedException(nameof(AccountDomain));
            Close(AccountCloseReason.Relogin);

            IAccountReentry reentry = ReentryProvider();
            ClientScope scope = _rootScope.CreateChild("Account");
            try
            {
                IMetaAccountSession account = new MetaAccountSession(_client, _identity, accountId, accessToken,
                    _template, _gmKey, reentry);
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
            IMetaAccountSession account = _account;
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
