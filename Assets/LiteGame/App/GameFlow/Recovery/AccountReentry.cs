using LiteGame.App.Contracts;
using LiteGame.App.Contracts.BattleLifecycle;
using LiteGame.Business.Account.Login.Logic.Contracts;
using System;
using System.Threading;
using Cysharp.Threading.Tasks;
using LiteFramework.Adapters.Unity;
using LiteFramework.Core.Event;
using LiteFramework.Core.Logging;

namespace LiteGame.App.GameFlow.Recovery
{
    /// <summary>
    /// 账号重入单点：订阅 <see cref="AccountAuthLostEvent"/> 领域事件，按序执行登出、离场、硬关域与回登录页。
    /// </summary>
    public sealed class AccountReentry : IAccountReentry, IDisposable
    {
        private readonly IAccountLoginControl _account;
        private readonly IBattleTerminator _battleTerminator;
        private readonly IAccountDomain _domain;
        private readonly ILoginSurface _surface;
        private readonly IEventSubscription _authLostSub;
        private bool _returning;
        private bool _navigating;
        private bool _disposed;

        public AccountReentry(IAccountLoginControl account, IBattleTerminator battleTerminator, IAccountDomain domain,
            ILoginSurface surface, IEventBus events = null)
        {
            _account = account ?? throw new ArgumentNullException(nameof(account));
            _battleTerminator = battleTerminator ?? throw new ArgumentNullException(nameof(battleTerminator));
            _domain = domain ?? throw new ArgumentNullException(nameof(domain));
            _surface = surface ?? throw new ArgumentNullException(nameof(surface));
            _authLostSub = events?.Subscribe<AccountAuthLostEvent>(OnAuthLost);
        }

        public async UniTask<bool> ReturnToLoginAsync(string reason, CancellationToken ct = default)
        {
            if (_disposed || ct.IsCancellationRequested || _returning) return false;
            if (_navigating)
            {
                if (_surface.IsLoginOpen) _navigating = false;   // 已落地：清记忆位
                return false;                                     // 开面在途：不重复导航
            }
            if (_surface.IsLoginOpen) return false;   // 已在登录页：不重复导航

            _returning = true;
            try
            {
                _account.Logout(reason);                                   // ① 令牌即弃
                bool leftMatch = await _battleTerminator.LeaveMatchAsync(ct);
                if (leftMatch) _domain.Close(AccountCloseReason.Logout);    // ③ 仅在可安全关闭时硬释放
                _navigating = true;
                _surface.ShowLogin(reason);                                // ④ 单写者替换为登录页
                if (_surface.IsLoginOpen) _navigating = false;             // 同步落地：无需记忆位
                Log.Info($"账号重入：已回登录页（reason={reason}, leftMatch={leftMatch}）", GameLogTags.Meta);
                return true;
            }
            finally
            {
                _returning = false;
            }
        }

        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true;
            _authLostSub?.Dispose();
        }

        private void OnAuthLost(AccountAuthLostEvent evt)
        {
            if (_disposed || evt == null) return;
            if (!_domain.IsOpen || !string.Equals(_domain.AccountId, evt.AccountId, StringComparison.Ordinal)) return;
            ReturnToLoginAsync(evt.Reason).ForgetLogged(nameof(AccountReentry));
        }
    }
}
