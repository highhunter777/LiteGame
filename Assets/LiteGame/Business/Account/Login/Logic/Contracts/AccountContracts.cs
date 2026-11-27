using System;
using System.Threading;
using Cysharp.Threading.Tasks;
using LiteFramework.Core.Scope;
using LiteProtocol.MetaWire.Login;

namespace LiteGame.Business.Account.Login.Logic.Contracts
{
    /// <summary>账户域关闭原因（日志/诊断用；不参与业务分支）。</summary>
    public enum AccountCloseReason
    {
        Relogin,
        Logout,
        AuthLost,
        Shutdown
    }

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

    public interface IAccountLogin
    {
        bool IsConfigured { get; }
        string AccountId { get; }
        string ServerUrl { get; }
        string Version { get; }

        UniTask<MetaResult<bool>> GuestLoginAsync(CancellationToken ct = default);
    }

    /// <summary>
    /// 登录态控制端口（账号重入消费的登出能力）：
    /// 只表达登出（令牌/账号即弃）；离场由拥有该用例的产品流程完成。零引擎——测试替身直替。
    /// </summary>
    public interface IAccountLoginControl
    {
        /// <summary>当前登录账号（null = 未登录）。</summary>
        string AccountId { get; }

        /// <summary>是否已登录（令牌在手）。</summary>
        bool IsLoggedIn { get; }

        /// <summary>清登录态（不落日志原文/不重放旧令牌）。</summary>
        void Logout(string reason);
    }

    /// <summary>
    /// 登录页展示端口（账号重入消费的 UI 能力）。
    /// 只表达"登录页在不在 / 把它换成登录页"，导航仍由导航单写者执行。
    /// </summary>
    public interface ILoginSurface
    {
        /// <summary>登录页是否已在场（幂等判据——重复重入不再导航）。</summary>
        bool IsLoginOpen { get; }

        /// <summary>把页面栈替换为登录页（收掉在开页面；忽略启动落点的一次性守卫）。</summary>
        void ShowLogin(string reason);
    }

    /// <summary>账号重入端口（恢复链/会话面调用的**单点入口**）。</summary>
    public interface IAccountReentry
    {
        /// <summary>清登录态 → 取消在途对局 → 回登录页；返回 true = 本次发生了重入。</summary>
        UniTask<bool> ReturnToLoginAsync(string reason, CancellationToken ct = default);
    }

    /// <summary>游客登录能力；账号功能不依赖大厅端点。</summary>
    public interface IAccountMetaClient
    {
        UniTask<MetaCall<GuestLoginInfo>> GuestLoginAsync(string deviceId, CancellationToken ct = default);
    }

    /// <summary>联机配置事实（入口落点判据）：页面/流程只需要"配没配服务器"，不需要联机服务本体。</summary>
    public interface IMetaConfigFacts
    {
        /// <summary>是否配置了联机入口（false = 一切入口显性失败——页面据此显示"未配置服务器"）。</summary>
        bool IsConfigured { get; }
    }

    /// <summary>账号域开启事实（登录成功后经领域事件队列广播）。</summary>
    public sealed class AccountOpenedEvent
    {
        public string AccountId { get; }
        public AccountOpenedEvent(string accountId) => AccountId = accountId ?? string.Empty;
    }

    /// <summary>账号域软关闭事实（令牌已吊销、等待在途对局清理）。</summary>
    public sealed class AccountRevokedEvent
    {
        public string AccountId { get; }
        public AccountCloseReason Reason { get; }

        public AccountRevokedEvent(string accountId, AccountCloseReason reason)
        {
            AccountId = accountId ?? string.Empty;
            Reason = reason;
        }
    }

    /// <summary>账号域硬关闭事实（会话与子作用域已释放）。</summary>
    public sealed class AccountClosedEvent
    {
        public string AccountId { get; }
        public AccountCloseReason Reason { get; }

        public AccountClosedEvent(string accountId, AccountCloseReason reason)
        {
            AccountId = accountId ?? string.Empty;
            Reason = reason;
        }
    }

    /// <summary>账号鉴权失效事实（如 Meta 返回 401；由流程层订阅触发重入登录）。</summary>
    public sealed class AccountAuthLostEvent
    {
        public string AccountId { get; }
        public string Reason { get; }

        public AccountAuthLostEvent(string accountId, string reason)
        {
            AccountId = accountId ?? string.Empty;
            Reason = reason ?? string.Empty;
        }
    }
}
