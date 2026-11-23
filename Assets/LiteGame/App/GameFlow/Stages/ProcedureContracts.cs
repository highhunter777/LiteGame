using LiteGame.App.GameFlow.Battle;
using LiteGame.Battle.Session.Entry.Logic.Contracts;
using System.Threading;
using Cysharp.Threading.Tasks;
using LiteGame.App.Contracts.BattleLifecycle;
using System;
using LiteFramework;

namespace LiteGame.App.GameFlow.Stages
{
    public enum ProcedureId
    {
        Main,
        Error,
        Match,
        Battle,
    }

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

        internal readonly LocalBattleRequest? LocalBattle;

        public ProcedureArgs(Exception error = null, IMatchSession session = null,
            bool testRoom = false, MetaJoin metaJoin = default)
            : this(error, session, testRoom, metaJoin, null) { }

        internal ProcedureArgs(Exception error, IMatchSession session, bool testRoom,
            MetaJoin metaJoin, RoomFlowOperation roomOperation, LocalBattleRequest? localBattle = null)
        {
            Error = error;
            Session = session;
            TestRoom = testRoom;
            MetaJoin = metaJoin;
            RoomOperation = roomOperation;
            LocalBattle = localBattle;
        }

        /// <summary>带上本次入场操作句柄（阶段机 payload 只读复制）。</summary>
        internal ProcedureArgs WithRoomOperation(RoomFlowOperation operation)
            => new ProcedureArgs(Error, Session, TestRoom, MetaJoin, operation, LocalBattle);

        internal static ProcedureArgs ForLocalBattle(LocalBattleRequest request, RoomFlowOperation operation)
            => new ProcedureArgs(null, null, false, default, operation, request);
    }

    /// <summary>
    /// 一次性事件等待（"订阅 → 完成源 → await → finally 必退订"的**单一实现**）：流程层等 Reliable 信令（JoinAck / StartGame）与对局结束共用。
    /// </summary>
    internal static class StageSignal
    {
        /// <summary>
        /// 等一次**无载荷**事件。<paramref name="alreadyDone"/> = 事件已发生（不订阅直接返回——
        /// 迟到订阅者不重等）。<paramref name="timeoutMs"/> &gt; 0 时叠加超时（超时走异常路径，与取消同形）。
        /// </summary>
        internal static async UniTask Wait<T>(Action<Action<T>> subscribe, Action<Action<T>> unsubscribe,
            bool alreadyDone, CancellationToken ct, int timeoutMs = 0)
        {
            if (alreadyDone) return;

            var ready = new UniTaskCompletionSource();
            void Handler(T _) => ready.TrySetResult();
            Action<T> onSignal = Handler;
            subscribe(onSignal);
            try
            {
                UniTask task = ready.Task;
                if (timeoutMs > 0) task = task.Timeout(TimeSpan.FromMilliseconds(timeoutMs));
                await task.AttachExternalCancellation(ct);
            }
            finally
            {
                unsubscribe(onSignal);        // 临时订阅必须退
            }
        }

        /// <summary>等一次**带载荷**事件并取载荷（如对局结束原因）。</summary>
        internal static async UniTask<T> WaitValue<T>(Action<Action<T>> subscribe, Action<Action<T>> unsubscribe,
            Func<T?> earlyResult, CancellationToken ct) where T : struct
        {
            T? early = earlyResult();
            if (early.HasValue) return early.Value;

            var ready = new UniTaskCompletionSource<T>();
            void Handler(T v) => ready.TrySetResult(v);
            Action<T> onSignal = Handler;
            subscribe(onSignal);
            try
            {
                return await ready.Task.AttachExternalCancellation(ct);
            }
            finally
            {
                unsubscribe(onSignal);        // 一次性等待：结束即退订
            }
        }
    }
}
