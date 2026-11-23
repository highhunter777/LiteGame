using LiteSim;
using LiteSim.World;
using LiteCodec.Snapshot;
using LiteGame.Battle.Session.Online.Logic;
using System;
using System.Threading;
using Cysharp.Threading.Tasks;
using LiteFramework;
using LiteSim.Determinism;
using LiteFramework.Core.Scope;

namespace LiteGame.Battle.Session.Logic.Contracts
{
    /// <summary>
    /// 表现视图端口（路线图 M0 接缝 1）：对局上下文只持本端口，不认识具体视图实现 （战斗表现 BattleEntityView 实现它）。
    /// </summary>
    public interface IBattleView
    {
        /// <summary>当前渲染帧（tick 帧轴；-1 = 尚无快照）。</summary>
        int RenderFrame { get; }

        /// <summary>视图逐帧推进（插值、实体视图、表现驱动）。</summary>
        void Tick(float realDelta);

        /// <summary>丢弃插值状态（重生/传送/重连后不跨段插值）。</summary>
        void ResetInterpolation();

        /// <summary>回滚重放（重放段事件一律静默）。</summary>
        void OnRollback(int replayedToFrame);

        /// <summary>和解发生（本地表现交给衰减收敛）。</summary>
        void OnReconcile(int frame);

        /// <summary>帧事件交付（逻辑帧边界；事件在 <paramref name="state"/> 的事件缓冲内）。</summary>
        void OnFrameEvents(SimWorldState state);

        /// <summary>本地实体对齐（首份快照确定本地槽位后调用）。</summary>
        void AlignLocal(long entityId);

        /// <summary>推入权威快照（视图插值源轮转；完整捕获而非增量）。</summary>
        void OnAuthoritativeSnapshot(SimWorldStateSnapshot snapshot);

        /// <summary>写入房级快照频率（Hz；JoinAck 权威值，插值窗口随之派生）。</summary>
        void SetSnapshotHz(int hz);
    }

    /// <summary>
    /// 视图组挂载接缝（**实现件内部面**，不进契约包）：把 BattleContext 挡在 IBattleViewGroup 之外——流程只经端口取件/驱动/释放，挂载由战斗域内的会话调用。
    /// </summary>
    public interface IBattleViewAttachment
    {
        /// <summary>建视图并接线（须在 StartGame 之后、对局场景组就位之后调用）。</summary>
        void Attach(BattleContext context, Action openBattleMenu = null);
    }

    /// <summary>
    /// 对局视图组端口（Battle 阶段唯一视图入口）：资源取件 → 建视图/接线 → 每帧驱动 → 逆序拆除。
    /// </summary>
    public interface IBattleViewGroup : IDisposable
    {
        /// <summary>取全部对局表现资源（逐项降级——缺美术不当对局失败）。</summary>
        UniTask LoadAsync(CancellationToken ct);

        /// <summary>每帧驱动视图消费者（主循环 Tick 之后调用）。</summary>
        void Tick(float elapseSeconds);

        /// <summary>渲染帧采样之前的诊断件驱动（编辑器专用；发布空实现）。</summary>
        void TickPreSample();
    }

    /// <summary>
    /// 视图组工厂端口（装配根注入）：把"视图域依赖 + 每局 account 作用域/开发叠加层/传送分发"
    /// 收在战斗域装配点，流程只拿 <see cref="IBattleViewGroup"/>。
    /// </summary>
    public interface IBattleViewGroupFactory
    {
        /// <summary>最近一次创建的视图组（**仅测试/诊断用**：冒烟用例向下转型真装配件核对观测面）。
        /// 未创建或已释放（装饰器 Dispose）= null，读数不持有视图组本体。</summary>
        IBattleViewGroup LastCreated { get; }

        /// <param name="account">本局 Account 作用域（视图在其下建 BattleView 子作用域）。</param>
        /// <param name="teleportDispatch">传送分发（开发形态本地服宿主钩子；可空）。</param>
        /// <remarks>开发叠加层不在签名里：它是实现件依赖，由装配期 <c>Func&lt;IBattleDevOverlay&gt;</c> 注入工厂
        /// （契约包不引用表现层类型，规范 04 §6.8 R-D）。</remarks>
        IBattleViewGroup Create(ClientScope account, Action<SimVector3> teleportDispatch);
    }
}
