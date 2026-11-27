using System;
using LiteFramework.Core.Event;
using LiteGame.Business.Account.Login.Logic.Contracts;

namespace LiteGame.Business.Account.Login.Logic
{
    /// <summary>一代账号的凭据与失效通知；鉴权失效经领域事件队列发布，由流程层订阅处理。</summary>
    internal sealed class AccountSession : IAccountSessionFacts
    {
        private readonly IEventBus _events;
        private string _token;

        public AccountSession(string accountId, string accessToken, IEventBus events = null)
        {
            AccountId = accountId ?? throw new ArgumentNullException(nameof(accountId));
            _token = accessToken;
            _events = events;
        }

        public string AccountId { get; }
        public bool IsLoggedIn => _token != null;
        internal bool TryGetAccessToken(out string token) { token = _token; return token != null; }
        public void Logout(string reason) => _token = null;

        internal void ObserveFailure(MetaFailure failure)
        {
            if (_events == null || _events.IsDisposed || failure == null || !failure.IsAuthLost || !IsLoggedIn) return;
            _events.PublishDomain(new AccountAuthLostEvent(AccountId, "meta." + failure.Reason));
        }
    }
}
