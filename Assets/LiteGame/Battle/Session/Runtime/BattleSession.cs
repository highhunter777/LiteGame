using LiteGame.Battle.Session.Room;
using LiteGame.Battle.View.Assembly;
using System;
using System.Runtime.ExceptionServices;
using System.Threading;
using Cysharp.Threading.Tasks;
using LiteFramework;
using LiteSync.Protocol.Proto;
using LiteSim;
using LiteGame.Battle.Input;

using LiteSync.Client;
using LiteGame.Battle.Session.Network;
using LiteGame.Battle.View;
using LiteGame.App.Development;
using LiteSim.Match;
using LiteSync.Client.Session;



namespace LiteGame.Battle.Session.Runtime
{
    /// <summary>
    /// 对局聚合（路线图 M0 接缝 4 / M2）：Match 域的唯一持有点——持有 BattleDomain （服务域 + BattleContext）。
    /// </summary>
    internal sealed class BattleSession : IBattleRun
    {
        private readonly IDevSession _dev;
        private readonly IBattleDevDiagnostics _diagnostics;
        private readonly IBattleClient _battle;
        private readonly CancellationTokenSource _waitCancellation;
        private IRoomSessionFace _roomSession;
        private MatchTestRules _devRules;
        private bool _diagnosticsAttachAttempted;
        private bool _disposed;

        public BattleDomain Match { get; }

        /// <summary>对局上下文（网络 + Sim + 表现端口）。</summary>
        public BattleContext Context => Match.Context;

        /// <summary>表现视图域（Battle 阶段创建后挂入；null = 尚未建立/已拆除）。</summary>
        public IBattleViewGroup View { get; private set; }

        /// <summary>本局规则实例（null = 常规房无测试规则）。</summary>
        public MatchTestRules Rules => Context.MatchRules;

        /// <summary>对局结束原因（未结束 = null）；流程只从会话读终局事实。</summary>
        public BattleRunOutcome? Outcome => Context.EndedReason;

        /// <summary>冻结的终局结果（结算页数据源；未结束 = null）。</summary>
        public MatchEnded MatchResult => Context.MatchResult;

        /// <summary>本地席位（-1 = 未分配）。</summary>
        public int PlayerId => Context.PlayerId;

        /// <summary>和解次数（诊断/日志）。</summary>
        public long ReconcileCount => Context.ReconcileCount;

        /// <summary>本局地图行键（JoinAck 权威事实）。</summary>
        public int MapId => _battle.Client.MapId;

        /// <summary>StartGame 是否已到达（重入/迟到等待用）。</summary>
        public bool HasStarted => _battle.Client.HasStartGame && _battle.Client.StartGame != null;

        /// <summary>解读世界是否已建立。</summary>
        public bool HasSimulation => Context.Sim != null;

        /// <summary>房间会话门面（与客户端端口同生共死；页面经 IRoomView 读房主事实）。</summary>
        public IRoomSessionFace RoomSession => _roomSession ??= new RoomSessionFace(_battle);

        public event Action<BattleRunOutcome> Ended;

        public BattleSession(BattleDomain match, IDevSession dev = null,
            IBattleDevDiagnostics diagnostics = null)
        {
            Match = match ?? throw new ArgumentNullException(nameof(match));
            _battle = Match.BattleClient;
            _dev = dev;
            _diagnostics = diagnostics;
            _waitCancellation = new CancellationTokenSource();
            try
            {
                Context.RulesBound += PublishRules;
                Context.Ended += OnContextEnded;
                MatchTestRules rules = Rules;
                if (rules != null) PublishRules(rules);
                _diagnosticsAttachAttempted = _diagnostics != null;
                _diagnostics?.Attach(Context);
            }
            catch (Exception failure)
            {
                _disposed = true;
                try { DetachBindings(failure); }
                finally
                {
                    try { _waitCancellation.Dispose(); }
                    catch (Exception cleanupFailure) { KeepFirstFailure(failure, nameof(CancellationTokenSource), cleanupFailure); }
                }
                throw;
            }
        }

        /// <summary>挂入视图域（Battle 阶段 StartGame 后建立；生命周期随本会话，先于 Match 域释放）。</summary>
        public void AttachView(IBattleViewGroup view)
        {
            if (_disposed) throw new ObjectDisposedException(nameof(BattleSession));
            View = view;
        }

        /// <summary>建视图并接线（对局场景组就位之后；<paramref name="openBattleMenu"/> = 对局菜单入口）。</summary>
        public void ActivateView(Action openBattleMenu = null)
        {
            if (_disposed) throw new ObjectDisposedException(nameof(BattleSession));
            IBattleViewGroup view = View
                ?? throw new InvalidOperationException("视图域未挂入：ActivateView 须在 AttachView 之后调用");
            (view as IBattleViewAttachment)?.Attach(Context, openBattleMenu);   // 挂载属实现件接缝（契约包不引 BattleContext）
        }

        /// <summary>拆视图域（幂等）：消费者/视图/租约作用域由视图组自身逆序完成。</summary>
        public void DetachView()
        {
            IBattleViewGroup view = View;
            View = null;
            view?.Dispose();
        }

        /// <summary>等 StartGame 或对局终止（true = 已开局）；在途等待随调用者取消或本会话释放而取消，退出必退订。</summary>
        /// <exception cref="ObjectDisposedException">本会话已释放。</exception>
        /// <exception cref="OperationCanceledException">在途等待被调用者取消或本会话释放。</exception>
        public async UniTask<bool> WaitStartedOrEndedAsync(CancellationToken ct)
        {
            if (_disposed) throw new ObjectDisposedException(nameof(BattleSession));
            if (HasStarted) return true;
            if (Outcome.HasValue) return false;

            CancellationToken ownerToken = _waitCancellation.Token;
            RoomClient client = _battle.Client;
            var ready = new UniTaskCompletionSource<bool>();
            void OnStart(StartGame _) => ready.TrySetResult(true);
            void OnEnd(BattleRunOutcome _) => ready.TrySetResult(false);
            try
            {
                client.OnStartGame += OnStart;
                Ended += OnEnd;
                // 订阅后按开局、终局顺序复检；无早到事实时，各事件与取消先到先得。
                if (HasStarted) return true;
                if (Outcome.HasValue) return false;
                using CancellationTokenRegistration ownerRegistration =
                    ownerToken.Register(() => ready.TrySetCanceled(ownerToken));
                using CancellationTokenRegistration callerRegistration =
                    ct.Register(() => ready.TrySetCanceled(ct));
                return await ready.Task;
            }
            finally
            {
                client.OnStartGame -= OnStart;
                Ended -= OnEnd;
            }
        }

        /// <summary>每帧驱动：瞄准世界注入 → 输入采样 → 对局上下文推进（唯一驱动入口）。</summary>
        public void Tick(float deltaSeconds, InputService input)
        {
            if (_disposed) return;
            if (input != null && Context.Sim != null)
            {
                // 解析失败一律给 -1（不可沿用 TryResolve 的 out 值：0 是合法槽位）。
                int localSlot = Context.LocalEntityId != 0
                    && Context.Sim.State.TryResolve(Context.LocalEntityId, out int resolved) ? resolved : -1;
                input.SetAimWorld(Context.Sim.State, localSlot);
                input.SampleOnRenderFrame(Context.LocalPosition);
            }
            Context.Tick(deltaSeconds);
        }

        /// <summary>主动离场（幂等）——经 <see cref="Ended"/> 收尾。</summary>
        public void Leave() => Context.Leave();

        /// <summary>规则实例变化（StartGame/权威 GM 位）→ 绑定到 dev 端口（投影读同一实例）。</summary>
        private void PublishRules(MatchTestRules rules)
        {
            // Attach 即使部分成功后抛错，仍按同实例契约补偿。
            _devRules = rules;
            _dev?.AttachMatchRules(rules);
        }

        private void OnContextEnded(BattleRunOutcome reason) => Ended?.Invoke(reason);

        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true;
            Exception failure = null;
            try { _waitCancellation.Cancel(); }
            catch (Exception cleanupFailure) { failure = KeepFirstFailure(failure, nameof(_waitCancellation), cleanupFailure); }
            failure = DetachBindings(failure);
            try { DetachView(); }
            catch (Exception cleanupFailure) { failure = KeepFirstFailure(failure, nameof(View), cleanupFailure); }
            try { Match.Dispose(); }
            catch (Exception cleanupFailure) { failure = KeepFirstFailure(failure, nameof(Match), cleanupFailure); }
            try { _waitCancellation.Dispose(); }
            catch (Exception cleanupFailure) { failure = KeepFirstFailure(failure, nameof(CancellationTokenSource), cleanupFailure); }
            if (failure != null) ExceptionDispatchInfo.Capture(failure).Throw();
        }

        // 构造回滚只撤自己的绑定；Match 由工厂在构造失败时释放。
        private Exception DetachBindings(Exception failure = null)
        {
            Context.RulesBound -= PublishRules;
            Context.Ended -= OnContextEnded;
            MatchTestRules rules = _devRules;
            _devRules = null;
            try
            {
                if (rules != null) _dev?.DetachMatchRules(rules);
            }
            catch (Exception cleanupFailure) { failure = KeepFirstFailure(failure, nameof(IDevSession), cleanupFailure); }
            bool detachDiagnostics = _diagnosticsAttachAttempted;
            _diagnosticsAttachAttempted = false;
            try
            {
                if (detachDiagnostics) _diagnostics.Detach(Context);
            }
            catch (Exception cleanupFailure) { failure = KeepFirstFailure(failure, nameof(IBattleDevDiagnostics), cleanupFailure); }
            return failure;
        }

        private static Exception KeepFirstFailure(Exception failure, string resource, Exception cleanupFailure)
        {
            if (failure == null) return cleanupFailure;
            failure.Data[resource] = cleanupFailure;
            return failure;
        }
    }
}
