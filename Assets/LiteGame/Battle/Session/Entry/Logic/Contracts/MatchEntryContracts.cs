using System;
using LiteProtocol.Proto;
using LiteGame.Battle.Session.Online.Logic.Contracts;
using LiteFramework;
using LiteNet.Transport;

namespace LiteGame.Battle.Session.Entry.Logic.Contracts
{
    /// <summary>
    /// 进房连接端口（流程段唯一认识的"连接"）：JoinAck 等待与传输泵。
    /// 实现归会话域（<c>MatchSession</c>）——流程不再直引 <c>BattleClient</c>。
    /// </summary>
    public interface IMatchJoin
    {
        /// <summary>JoinAck 到达（一次性等待；临时订阅由等待方退订）。</summary>
        event Action<JoinAck> Joined;

        /// <summary>推进接收泵（KCP 握手与收包）。</summary>
        void TickIncoming();

        /// <summary>推进发送泵（KCP 发包）。</summary>
        void TickOutgoing();
    }

    /// <summary>
    /// Match 会话端口（会话域产物）：流程段持有/移交的**唯一会话句柄**——把三个已端口化的面拼成一份契约： 对局材料与 Account 资源域（IMatchRuntime，Battle 侧声明）。
    /// </summary>
    public interface IMatchSession : IMatchRuntime, IMatchJoin, IDisposable
    {
    }

    /// <summary>
    /// Match 域会话工厂（《客户端依赖注入专项设计》§6 服务作用域）：把动态进房参数变成可移交的 IMatchSession——**类型化工厂**（不用裸 new + 手工拼作用域散落进流程）。
    /// </summary>
    public interface IMatchSessionFactory
    {
        /// <summary>建 Match 会话：Match Scope（资源域）+ Match 服务域 + 会话客户端端口
        /// <c>IBattleClient</c>（经 <c>IBattleClientFactory</c> 创建，已发 Join）。
        /// 失败就地回滚（作用域与服务域 Dispose 后重抛）。</summary>
        IMatchSession Create(string host, int port, string roomId, string token, bool testRoom);
    }

    /// <summary>联机进房参数（批C：Meta 签发的 Join Ticket——真实身份经服务端验签；
    /// 开发与正式构建同链，区别于 <c>ProcedureArgs.TestRoom</c> 的测试身份）。
    /// Host/Port 来自票据 Address 解析（RoomEndpoint）；Ticket 为服务端签发的不透明串。</summary>
    public readonly struct MetaJoin
    {
        public readonly string Host;
        public readonly int Port;
        public readonly string RoomId;
        public readonly string Ticket;

        public MetaJoin(string host, int port, string roomId, string ticket)
        {
            Host = host;
            Port = port;
            RoomId = roomId;
            Ticket = ticket;
        }
    }
}
