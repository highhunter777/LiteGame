using System;
using System.Threading;
using Cysharp.Threading.Tasks;
using LiteFramework.Core.Scope;

namespace LiteGame.Business.Account.Login.Logic.Contracts
{
    public interface IAccountSessionFacts
    {
        string AccountId { get; }
        bool IsLoggedIn { get; }
    }

    /// <summary>登录域（Meta 侧）：登录开、登出/401/宿主关闭关；持每账户会话与作用域。</summary>
    public interface IAccountDomain : IDisposable
    {
        bool IsOpen { get; }
        string AccountId { get; }

        /// <summary>部署是否配置了联机入口（默认 true；生产实现读部署事实）。</summary>
        bool IsConfigured => true;
        ClientScope Scope { get; }
        IAccountSessionFacts Account { get; }

        UniTask<MetaCall<T>> ExecuteAuthorizedAsync<T>(
            Func<string, CancellationToken, UniTask<MetaCall<T>>> request, CancellationToken ct);

        void Open(string accountId, string accessToken);
        void Revoke(AccountCloseReason reason);
        void Close(AccountCloseReason reason);
    }
}
