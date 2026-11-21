using LiteGame.App.Diagnostics.Logging;
using LiteGame.Battle.Session.Identity;
using LiteSim.Combat.Config;
using System;
using System.Threading;
using LiteFramework;
using LiteFramework.Hosting.Identity;
using LiteNet.Quality;
using LiteSync.Protocol;
using LiteSync.Snapshot;
using LiteSim;
using LiteSim.Combat;
using LiteSim.Weapons;
using LiteSim.Map;
using LiteSim.Determinism;
using LiteGame;
using LiteGame.Modules.Config;
using LiteGame.Battle.Input;

using LiteGame.Battle.Feedback;
using LiteGame.Battle.Session.Network;
using LiteGame.Battle.Session.Simulation;
using LiteGame.Battle.View;
using LiteFramework.Core.Event;
using LiteFramework.Core.Logging;
using LiteFramework.Core.Scope;
using LiteSim.Match;
using LiteSim.World;
using LiteSync.Client.Prediction;
using LiteSync.Client.Session;


namespace LiteGame.Battle.Session.Runtime
{
    /// <summary>
    /// 对局上下文：一局对局的**运行态编排**——网络事件 → 持久镜像重建（协议单源 SnapshotReassembler）→ 预测/和解（RollbackSim）→ 表现视图（BattleEntityView/相机/动画）→ 输入上行。
    /// </summary>
    public sealed class BattleContext : IDisposable
    {
        /// <summary>未标注形态的默认房间规模（2 人房；JoinAck.expected_players = 0 时回落——
        /// 嵌入式/测试直构形态与地图的"首图口径"同款先例）。</summary>
        public const int DefaultExpectedPlayers = 2;

        /// <summary>本局房间规模（**定容依据**：预测世界席位/输入模板/本地服席位——JoinAck 定值）。
        /// 两端 StartGame 世界重建同用此值（＝房间 `RoomConfig.ExpectedPlayers`）。</summary>
        public int ExpectedPlayers { get; }

        /// <summary>对局结束（恰好一次；Dispose 不触发——那是清理不是结束）。</summary>
        public event Action<BattleRunOutcome> Ended;
        public BattleRunOutcome? EndedReason { get; private set; }

        public ClientSessionPhase SessionPhase => _battle.Phase;
        public int PlayerId => _battle.PlayerId;
        /// <summary>本局标识（StartGame.MatchId；空 = 未开局）——日志关联/现场包共用。</summary>
        public string MatchId => _matchId;
        /// <summary>本局玩法配置摘要（ConfigHash 复算值；0 = 未校验）——现场包身份面。</summary>
        public uint ConfigDigest => _state.ConfigDigest;

        /// <summary>现场包身份（BuildHash/AppVersion/Platform；装配注入，测试可为空）。</summary>
        public DiagnosticIdentity DiagnosticsIdentity => _diagnosticsIdentity;
        public LiteSync.Protocol.Proto.MatchEnded MatchResult => _battle.MatchResult;

        /// <summary>本地玩家实体 Id（0 = 尚未对齐——首份快照按 Slot==PlayerId 解析）。</summary>
        public long LocalEntityId => _state.LocalEntityId;

        /// <summary>本地预测/和解 Sim（StartGame 后可用；null = 对局尚未建立）。</summary>
        public RollbackSim Sim => _state.Sim;

        /// <summary>本局预测与表现共用的武器表引用；StartGame 成功建 Sim 后可用，建局前或 Dispose 后为 null。</summary>
        internal WeaponTable Weapons => _state.Weapons;
        internal float AimMoveSpeed => _state.AimMoveSpeed;

        /// <summary>权威快照镜像（首份快照落地前为 null）。**公共事实 HUD 的读源**（排行榜 KDA/
        /// 阵亡复活帧/保护期等）——预测态只服务本地手感，不得回灌公共展示（否则预测击杀会先上板、
        /// 预测死亡会驱动阵亡面板）。</summary>
        public SimWorldState AuthorityState => _state.AuthorityState;

        /// <summary>判定用地图（两端单源：同一份 `Map/tbmap.bytes` 经共享投影 `MapTableProjection` 产出
        /// ——服务端 `ServerMapLoader`／客户端 `IMatchRuntime.Maps` 同代码同数据；表现消费者读它——
        /// 瞄准激光的障碍射线等 View 侧判定共享同一份，不另建第二事实源）。</summary>
        public SimMapData Map => _state.Map;

        /// <summary>本局规则持有件（进房装配带入的种子规则；StartGame 绑定后同实例；null = 无测试规则）。
        /// **表现消费者经构造注入本引用**（如瞄准激光的爆头带覆写）——不读静态读口，
        /// 常规房/正式包的静态差异不会漏进表现判定。</summary>
        public MatchTestRules MatchRules => _state.Rules;

        /// <summary>最近一次收到的快照帧号（诊断/兜底——视点帧请用 <see cref="ViewRenderFrame"/>）。</summary>
        public int LastSnapshotFrame => _battle.LastSnapshotFrame;

        /// <summary>视图当前渲染帧（tick 帧轴；延迟补偿的 `viewFrame` 单源）。视图未挂/尚无快照时
        /// 回落 <see cref="LastSnapshotFrame"/>（纯会话/测试形态）。</summary>
        public int ViewRenderFrame => View != null && View.RenderFrame >= 0
            ? View.RenderFrame
            : (LastSnapshotFrame >= 0 ? LastSnapshotFrame : 0);

        /// <summary>和解次数（本地预测被权威覆盖的次数；诊断/DevHud）。</summary>
        public long ReconcileCount => _state.ReconcileCount;

        /// <summary>公共战斗事件面（命中/击杀/开火的统一入口；独立事件批 <c>PacketType.CombatEvents</c>）。
        /// 取代原 <c>KillFeed</c>/<c>FireFeed</c>/<c>HitFeed</c> 三件——一条去重分发路径，按 kind 分流。</summary>
        public PublicCombatFeed CombatFeed => _combatFeed;

        /// <summary>网络质量观测（会话面透传——HUD 展示；表现/诊断面，不参与判定）。</summary>
        public NetworkQuality NetworkQuality => _battle.Quality;

        internal IBattleClient SessionClient => _battle;
        internal BattleDebugPort DebugPort { get; }

        private readonly BattleLogContext _battleLogContext;
        private readonly IBattleClient _battle;
        private readonly BattleSimulationState _state;
        private readonly Action<MatchTestRules> _publishRules;
        private readonly ClientScope _matchScope;
        private readonly DiagnosticIdentity _diagnosticsIdentity;
        private readonly BattleInputPipeline _inputs;      // 输入三件（顺序与上行）
        private readonly IEventBus _events;                // 局内事件总线（Match Scope；null = 测试直构）

        /// <summary>局内事件总线（Match 作用域；null = 测试直构，表现层据此判空）。</summary>
        public IEventBus Events => _events;
        private readonly PublicCombatFeed _combatFeed = new PublicCombatFeed();       // 公共战斗事件面（独立事件批 → 按 kind 分流入队）

        private IBattleView _wiredView;                    // 已接线的视图（重复绑定先摘旧——event 叠加防重）

        /// <summary>本局规则实例绑定/更新通知（Session 据此把实例绑定到 `IDevSession`，供调试投影读）。</summary>
        public event Action<MatchTestRules> RulesBound;

        private bool _disposed;
        private int _ended;

        // ---- 诊断现场包（mismatch/配置身份不符/托管异常时落本地；不在正常路径产生 IO）----。
        private string _matchId = string.Empty;
        private readonly BattleDiagnosticsRecorder _diagnostics = new BattleDiagnosticsRecorder();

        /// <summary>表现视图端口（视图建后挂上；null = 无视图——纯会话/测试形态仍完整可跑）。</summary>
        public IBattleView View { get; private set; }

        /// <summary>
        /// 采样/上下文门/帧边界门都在服务里。
        /// </summary>
        /// <param name="inputProvider">本地输入源（<see cref="InputService"/>：
        /// <param name="map">判定地图（**必填**——装配点经 `IMatchRuntime.Maps` 注入；D22：无回退地图，
        /// <param name="gameplayDigestBase">本地装载产物的玩法数据身份**基摘要**
        public BattleContext(IBattleClient battle, ClientScope accountScope, BattleLogContext battleLogContext,
            InputService inputProvider = null, SimMapData map = null, uint gameplayDigestBase = 0,
            MatchTestRules rules = null, IEventBus events = null,
            IMatchIdentity matchIdentity = null, DiagnosticIdentity? diagnosticsIdentity = null)
        {
            _battleLogContext = battleLogContext ?? throw new ArgumentNullException(nameof(battleLogContext));
            _battle = battle ?? throw new ArgumentNullException(nameof(battle));
            if (accountScope == null) throw new ArgumentNullException(nameof(accountScope));
            if (map == null) throw new ArgumentException(
                "地图必填——装配经 IMatchRuntime.Maps 注入（D22：无回退地图）", nameof(map));
            DebugPort = new BattleDebugPort(_battle.Disconnect, _battle.BeginReconnect);
            _publishRules = PublishRules;
            _state = new BattleSimulationState(map,
                matchIdentity ?? new GameplayMatchIdentity(gameplayDigestBase), rules);
            _diagnosticsIdentity = diagnosticsIdentity ?? new DiagnosticIdentity(string.Empty,
                UnityEngine.Application.version, UnityEngine.Application.platform.ToString());
            _events = events;         // 局内事件总线（Match Scope 持有；null = 测试直构）
            // 定容依据＝**JoinAck 权威事实**（开房参数批：玩家开房时可选人数；0 = 未标注 → 默认 2 座回落）。
            // 构造点晚于 JoinAck（同地图：MapId 已定值）——见 BattleDomainFactory 装配序。
            ExpectedPlayers = battle.ExpectedPlayers > 0
                ? battle.ExpectedPlayers
                : DefaultExpectedPlayers;
            _inputs = new BattleInputPipeline(_battle, inputProvider, ExpectedPlayers);
            try
            {
                _matchScope = accountScope.CreateChild("Battle");
                // 先登记退订，再接线；构造失败也能撤销已成功的订阅。
                _matchScope.Register(new DelegatedDisposable(() =>
                {
                    _battle.StartGameReceived -= OnStartGame;
                    _battle.SnapshotReceived -= OnSnapshot;
                    _battle.CombatEventsReceived -= OnCombatEvents;
                    _battle.MatchEndedReceived -= OnMatchEnded;
                    _battle.ReconnectResponseReceived -= OnReconnectResponse;
                    _battle.PhaseChanged -= OnPhaseChanged;
                    UnityEngine.Application.logMessageReceivedThreaded -= OnUnityLogForDiagnostics;
                }));
                _battle.StartGameReceived += OnStartGame;
                _battle.SnapshotReceived += OnSnapshot;
                _battle.CombatEventsReceived += OnCombatEvents;
                _battle.MatchEndedReceived += OnMatchEnded;
                _battle.ReconnectResponseReceived += OnReconnectResponse;
                _battle.PhaseChanged += OnPhaseChanged;
                UnityEngine.Application.logMessageReceivedThreaded += OnUnityLogForDiagnostics;

                // 补上接线前已到达的开局/终局事实。
                var late = _battle.StartGame;
                if (late != null) OnStartGame(late);
                var result = _battle.MatchResult;
                if (result != null) OnMatchEnded(result);
            }
            catch (Exception failure)
            {
                var cleanup = new BattleCleanup(failure);
                cleanup.Try(() => _matchScope?.Dispose(), nameof(ClientScope));
                cleanup.Try(() => _battleLogContext.ClearMatchContext(_matchId), nameof(_battleLogContext.ClearMatchContext));
                cleanup.AttachDiagnostics();
                throw;
            }
        }

        /// <summary>
        /// 挂上表现视图端口（须在 StartGame 之后调用：视图要本地预测态 <see cref="RollbackSim.State"/>）。
        /// 视图生命周期由调用方（ProcedureBattle 的视图域）随 Battle Scope 收尾；本方法只做接线与首帧对齐。
        /// </summary>
        public void AttachView(IBattleView view)
        {
            if (_disposed) throw new ObjectDisposedException(nameof(BattleContext));
            View = view ?? throw new ArgumentNullException(nameof(view));

            // 回滚/和解 → 视图静默闸；帧事件在**逻辑帧边界**交付（事件是帧内瞬态，事后轮询读不到）。
            if (_state.Sim != null)
            {
                WireSimulationToView(view);
                View.AlignLocal(_state.LocalEntityId);
            }
        }

        /// <summary>
        /// 挂输入源（<see cref="InputService"/> 的注入点；null = 恢复空输入）。
        /// 与 ctor 的 inputProvider 同义，供"视图建在上下文之后"的装配序使用。
        /// </summary>
        public void AttachInput(InputService provider) => _inputs.Input = provider;

        /// <summary>本地玩家**预测**位置（诊断/瞄准原点族——不读视图 Transform，避免平滑误差回灌输入）。
        /// 未对齐/未开局时返回原点。</summary>
        public SimVector3 LocalPosition => _state.LocalPosition;

        /// <summary>
        /// 客户端输入提前量（帧）：本地采样后按 Frame + 本值 提前上行，服务器 InputGate 预存未来帧。
        /// </summary>
        public const int InputLeadFrames = 3;

        /// <summary>
        /// 每帧驱动（唯一驱动入口）：网络双泵 → 输入上行与预测推进 → 表现视图。
        /// </summary>
        public void Tick(float realDelta)
        {
            if (_disposed) return;
            _events?.Tick(realDelta);       // 局内延迟事件：帧首派发，先于网络/输入/模拟
            _battle.TickIncoming();

            // ① 输入三件（采样入史 → 同一份上行 → 沿用帧预发）——必须**先于**本地服步进（顺序理由见管线类注释）。
            // viewFrame = 视图当前渲染帧（jitter buffer 帧轴）：开火回溯必须以"玩家看到的过去"为锚。
            int inputFrame = _state.Sim != null ? _state.Sim.State.Frame + InputLeadFrames : -1;
            int viewFrame = ViewRenderFrame;
            if (_state.Sim != null) _inputs.FeedAndSendInputs(_state.Sim, _state.LocalEntityId, inputFrame, realDelta, viewFrame);

            _battle.TickOutgoing();          // ② 本地服步进（含快照同步投递）

            if (_state.Sim == null || _ended != 0) return;

            _state.Sim.Tick(realDelta);
            _battleLogContext.SetFrame(_matchId, _state.Sim.State.Frame);

            _inputs.ResendCarriedFrames(_state.Sim, _state.LocalEntityId, inputFrame, viewFrame);

            View?.Tick(realDelta);               // 表现视图（网络/Sim 之后：本帧权威已应用）
        }

        /// <summary>主动离场（幂等）——流程层据 <see cref="Ended"/> 收尾回 Main。</summary>
        public void Leave() => End(BattleRunOutcome.Leave);

        private void End(BattleRunOutcome reason)
        {
            if (Interlocked.Exchange(ref _ended, 1) != 0) return;   // 恰好一次（重复 Leave 不重复发）
            if (reason == BattleRunOutcome.Leave) _battle.SendLeave();   // 先告知服务端释放席位（未入座/已断开自动 no-op）
            EndedReason = reason;
            Ended?.Invoke(reason);
        }

        // ---- 网络事件处理 ----。

        /// <summary>StartGame：先过**玩法数据身份校验**（与服务器 `ConfigHash` 复算比对，不等即拒局——
        /// 见方法内注释），再按服务器 seed 重建同构世界（预测的前提——两端世界构造必须逐位一致）。</summary>
        private void OnStartGame(LiteSync.Protocol.Proto.StartGame sg)
        {
            if (_disposed || _state.Sim != null) return;
            _matchId = sg.MatchId ?? string.Empty;
            _battleLogContext.SetMatchContext(_matchId, PlayerId);
            if (!_state.Start(sg, ExpectedPlayers, _publishRules))
            {
                CaptureDiagnosticsBundle(0, "config-digest-mismatch");
                End(BattleRunOutcome.SessionFailed);
                return;
            }
            if (View != null) WireSimulationToView(View);
        }

        private void PublishRules(MatchTestRules rules) => RulesBound?.Invoke(rules);

        /// <summary>Sim → 视图接线（单写者：重复绑定先摘旧视图，避免 event 叠加重复投递）。</summary>
        private void WireSimulationToView(IBattleView view)
        {
            view.SetSnapshotHz(_battle.SnapshotHz > 0 ? _battle.SnapshotHz : global::LiteSync.Protocol.ProtocolConstants.DefaultSnapshotHz);
            if (_state.Sim == null) return;
            if (_wiredView != null)
            {
                _state.Sim.OnRollback -= _wiredView.OnRollback;
                _state.Sim.OnReconcile -= _wiredView.OnReconcile;
                _state.Sim.OnFrameEvents -= _wiredView.OnFrameEvents;
            }
            _wiredView = view;
            if (view == null) return;
            _state.Sim.OnRollback += view.OnRollback;
            _state.Sim.OnReconcile += view.OnReconcile;
            _state.Sim.OnFrameEvents += view.OnFrameEvents;
        }

        private void OnMatchEnded(LiteSync.Protocol.Proto.MatchEnded result)
        {
            if (_disposed) return;
            // 未开局即收到终局（Sim 未建）＝等待期房间被服务器中止：按 Aborted 收尾——流程层 回 Main、房间页替换回大厅（页面流对非 Completed 的处置），不进结算页（空结果无从展示）。
            End(_state.Sim == null ? BattleRunOutcome.Aborted : BattleRunOutcome.Completed);
        }

        /// <summary>快照：镜像重建 → 和解（比对/覆盖/重放）→ 视图插值源推进。首份快照对齐本地实体 Id。</summary>
        private void OnSnapshot(LiteSync.Protocol.Proto.StateSnapshot snapshot)
        {
            if (_disposed || _state.Sim == null) return;   // Sim 未建：丢弃（Reliable StartGame 随后即到）

            if (_state.ApplySnapshot(snapshot, PlayerId, View, _publishRules))
            {
                _battle.SendMismatch(snapshot.Frame);
                CaptureDiagnosticsBundle(snapshot.Frame, "checksum-mismatch");
            }
            _state.PushToView(View);
        }

        /// <summary>
        /// Unity 托管异常钩子（任意线程）：Exception/Assert → 客户端现场包。
        /// </summary>
        private void OnUnityLogForDiagnostics(string condition, string stackTrace, UnityEngine.LogType type)
        {
            if (_disposed) return;
            _diagnostics.CaptureException(condition, stackTrace, type, _matchId,
                _state.Sim?.State?.Frame ?? 0, _state.LocalEntityId, _state.ReconcileCount, _state.ConfigDigest, _diagnosticsIdentity);
        }

        private void CaptureDiagnosticsBundle(int frame, string reason)
            => _diagnostics.Capture(frame, reason, _matchId, _state.LocalEntityId, _state.ReconcileCount, _state.ConfigDigest, _diagnosticsIdentity);

        /// <summary>
        /// 公共战斗事件批（独立包）：去重后按 kind 分流到表现面队列。
        /// </summary>
        private void OnCombatEvents(LiteSync.Protocol.Proto.CombatEventBatch batch)
        {
            if (_disposed) return;
            _combatFeed.Ingest(batch);
        }

        /// <summary>
        /// 重连恢复（§9.3 步骤 3~5）：仅 Restoring 相位可应用——权威全量重建镜像 → 和解到该帧 →
        /// <see cref="IBattleClient.CompleteRestore"/> 发恢复 ACK（服务器收到前抑制本席位增量广播）。
        /// </summary>
        private void OnReconnectResponse(LiteSync.Protocol.Proto.ReconnectResponse response)
        {
            if (_disposed) return;
            if (!response.Ok || _battle.Phase != ClientSessionPhase.Restoring) return;

            // 重连：不重播断线前事件（恢复后的第一份事件批按"首份"处理——只标记已见）。
            _combatFeed.Reset();

            _state.Restore(response.Snapshot, PlayerId, View);

            _battle.CompleteRestore();
        }

        /// <summary>相位迁移：断线自动重连（凭票据；调试开关可抑制）；Failed → 对局终结（流程层裁决去留）。</summary>
        private void OnPhaseChanged(ClientSessionPhase from, ClientSessionPhase to)
        {
            if (_disposed) return;
            switch (to)
            {
                case ClientSessionPhase.SuspectedLost:
                    if (DebugPort.SuppressAutoReconnect) break;   // 调试：停在断线态，等待手动重连（发布无写入者 = 恒 false）
                    _battle.BeginReconnect();            // false = 无票据（内部已转 Failed，下一事件收口）
                    break;
                case ClientSessionPhase.Failed:
                    End(BattleRunOutcome.SessionFailed);
                    break;
            }
        }

        /// <summary>拆订阅 → Battle Scope.Dispose（LIFO 释放对局资源）。不触发 <see cref="Ended"/>。</summary>
        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true;
            _state.Clear();
            _battleLogContext.ClearMatchContext(_matchId);          // 只清本局（旧局晚拆不清新局）
            _matchScope.Dispose();                        // 订阅退订经 Scope 登记面执行（含 DisposeFailures 聚合）
        }
    }

    /// <summary>对局网络调试口：仅提供断线、手动重连和自动重连抑制；发布形态不开启抑制。</summary>
    public sealed class BattleDebugPort
    {
        private readonly Action _disconnect;
        private readonly Func<bool> _beginReconnect;

        internal BattleDebugPort(Action disconnect, Func<bool> beginReconnect)
        {
            _disconnect = disconnect;
            _beginReconnect = beginReconnect;
        }

        internal void ForceDisconnect() => _disconnect();
        internal bool BeginReconnect() => _beginReconnect();

        /// <summary>true = <see cref="ClientSessionPhase.SuspectedLost"/> 时不自动重连（停在断线态等手动恢复）。</summary>
        public bool SuppressAutoReconnect { get; set; }
    }
}
