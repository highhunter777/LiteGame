using LiteGame.App.Contracts.Diagnostics;
using LiteFramework.Adapters.Unity.Async;
using LiteFramework.Core.Logging;
using LiteGame.Business.Account.Login.Logic.Contracts;
using System;
using Cysharp.Threading.Tasks;

namespace LiteGame.Business.Account.Login.Logic
{
    /// <summary>一代账号的凭据与失效通知；业务调用方必须核对当前会话身份。</summary>
    internal sealed class AccountSession : IAccountSessionFacts
    {
        private readonly IAccountReentry _reentry;
        private string _token;
        public AccountSession(string accountId, string accessToken, IAccountReentry reentry = null)
        {
            AccountId = accountId ?? throw new ArgumentNullException(nameof(accountId));
            _token = accessToken;
            _reentry = reentry;
        }
        public string AccountId { get; }
        public bool IsLoggedIn => _token != null;
        internal bool TryGetAccessToken(out string token) { token = _token; return token != null; }
        public void Logout(string reason) => _token = null;
        internal void ObserveFailure(MetaFailure failure)
        {
            if (_reentry == null || failure == null || !failure.IsAuthLost) return;
            ReenterAsync("meta." + failure.Reason).ForgetLogged("AccountSession");
        }
        private async UniTask ReenterAsync(string reason)
        {
            await UniTask.Yield();
            if (!IsLoggedIn) return;
            try { await _reentry.ReturnToLoginAsync(reason); }
            catch (Exception ex) { Log.Error("账号重入失败:" + ex.Message, GameLogTags.Meta); }
        }
    }
}
