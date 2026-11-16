using System;
using LiteFramework;
using LiteFramework.Core.Scope;


namespace LiteGame.Account
{
    /// <summary>登录域（Meta 侧）：登录开、登出/401/宿主关闭关；持每账户会话与作用域。</summary>
    public interface IAccountDomain : IDisposable
    {
        bool IsOpen { get; }
        string AccountId { get; }

        /// <summary>部署是否配置了联机入口（默认 true；生产实现读部署事实）。</summary>
        bool IsConfigured => true;
        ClientScope Scope { get; }
        AccountSession Account { get; }

        void Open(string accountId, string accessToken);
        void Revoke(AccountCloseReason reason);
        void Close(AccountCloseReason reason);
    }
}
