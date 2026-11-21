using System.Threading;
using Cysharp.Threading.Tasks;
using LiteGame.Battle.Session.Entry;
using LiteGame.Battle.Session.Runtime;
using LiteGame.Battle.Session;
using LiteGame.Battle.Session.RoomFlow;
using System;
using LiteFramework;


namespace LiteGame.App.Lifecycle
{
    /// <summary>
    /// 流程迁移 payload（通用状态机 `StageMachine&lt;ProcedureId, ProcedureArgs&gt;` 的 `TReq`）：
    /// **每次迁移随参数带**，编译期强类型。所有字段只读；每次 `Request` 覆盖上一次（last-wins 与迁移目标同源）。
    /// </summary>
    public readonly struct ProcedureArgs
    {
        /// <summary>失败原因（`ProcedureId.Error` 阶段读；其余阶段为 null）。</summary>
        public readonly Exception Error;

        /// <summary>Match 会话（`ProcedureId.Match` 产出 → `Battle` 消费——跨阶段移交所有权；
        /// Battle 离场时由对局/会话运行面负责其域收尾）。实参是 <see cref="IMatchSession"/> 端口，不是会话实现件。</summary>
        public readonly IMatchSession Session;

        /// <summary>本地测试模式意图（`Main` 消费进房请求 → `Match` 读）：开发模式直连外部 Room-Test
        /// （规则持有件 <see cref="LiteSim.MatchTestRules"/>——见 ProcedureMatch 入口口径）——开发/测试专用，正式包无该入口。</summary>
        public readonly bool TestRoom;

        /// <summary>联机进房参数（批C：Meta 签发的 Join Ticket——真实身份经服务端验签；
        /// 开发与正式构建同链，区别于 TestRoom 的测试身份）。形状见 <see cref="MetaJoin"/>。</summary>
        public readonly MetaJoin MetaJoin;

        /// <summary>本次入场的操作句柄（阶段执行体验活/接管用；纯启动/测试参数时为 null）。</summary>
        internal readonly RoomFlowOperation RoomOperation;

        internal readonly OfflineTrainingRequest OfflineTraining;

        public ProcedureArgs(Exception error = null, IMatchSession session = null,
            bool testRoom = false, MetaJoin metaJoin = default)
            : this(error, session, testRoom, metaJoin, null) { }

        internal ProcedureArgs(Exception error, IMatchSession session, bool testRoom,
            MetaJoin metaJoin, RoomFlowOperation roomOperation, OfflineTrainingRequest offlineTraining = null)
        {
            Error = error;
            Session = session;
            TestRoom = testRoom;
            MetaJoin = metaJoin;
            RoomOperation = roomOperation;
            OfflineTraining = offlineTraining;
        }

        /// <summary>带上本次入场操作句柄（阶段机 payload 只读复制）。</summary>
        internal ProcedureArgs WithRoomOperation(RoomFlowOperation operation)
            => new ProcedureArgs(Error, Session, TestRoom, MetaJoin, operation, OfflineTraining);

        /// <summary>训练入场先关闭菜单，资源释放后等待菜单恢复再回 Main。</summary>
        internal static ProcedureArgs ForOfflineTraining(
            Func<CancellationToken, UniTask> preparePages, Func<CancellationToken, UniTask> returnToMenu)
            => new ProcedureArgs(null, null, false, default, null,
                new OfflineTrainingRequest(preparePages, returnToMenu));
    }
}
