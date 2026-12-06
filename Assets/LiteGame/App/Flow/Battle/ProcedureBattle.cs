using LiteFramework.Core.Event;
using LiteGame.App.Contracts;
using LiteGame.Battle.World.Camera.Presentation;
using LiteGame.Battle.Combat.Input.Logic;
using LiteGame.Battle.World.Map.Logic.Contracts;
using LiteGame.Battle.Session.Entry.Logic.Contracts;
using LiteGame.Battle.Session.Local.Logic;
using LiteGame.Battle.Session.Local.Logic.Contracts;
using LiteGame.Battle.Session.Logic;
using LiteGame.Battle.Session.Logic.Contracts;
using LiteGame.Battle.Session.Online.Logic.Contracts;
using LiteGame.Battle.World.View.Presentation.Assembly;
using LiteGame.App.Contracts.BattleLifecycle;
using LiteGame.App.Flow.Stages;
using LiteGame.App.Flow.Recovery;
using System;
using System.Threading;
using Cysharp.Threading.Tasks;
using LiteFramework;
using LiteGame.HotFramework.UI.Feedback;
using LiteProtocol.Proto;
using LiteSim;
using UnityEngine;
using LiteGame;


using LiteGame.App.Boot;
using LiteFramework.Core.Errors;
using LiteFramework.Core.Fsm;
using LiteFramework.Core.Logging;
using LiteFramework.Core.Scope;
using LiteFramework.Services.Recovery;
using LiteFramework.Services.Scene;

using LiteFramework.Adapters.Unity;


namespace LiteGame.App.Flow.Battle
{
    /// <summary>对局流程使用的页面协作端口。</summary>
    public interface IBattlePresentationFlow
    {
        /// <summary>当前恢复入口代次，供本局清理完成后的恢复判定使用。</summary>
        long RecoveryGeneration { get; }

        UniTask PrepareLocalBattlePagesAsync(CancellationToken ct);
        void OpenBattleSettings();
        void EnableBattleMenuBack();
        void DisableBattleMenuBack();
        void CloseRoomIfOpen();
    }

    /// <summary>对局流程构造依赖包（收口原 15 参数构造函数）。</summary>
    internal struct ProcedureBattleDeps
    {
        public InputService Input;
        public ICameraService Camera;
        public IBattleViewGroupFactory Views;
        public IMatchSessionFactory MatchSessions;
        public RoomFlowLifetime Lifetime;
        public CancellationToken RootToken;
        public bool RequireCamera;
        public IBattleRunFactory Runs;
        public IBattlePresentationFlow Pages;
        public ISceneService Scenes;
        public IMapProvider Maps;
        public FeedbackService Feedback;
        public OfflineTrainingFactory OfflineTraining;
        public IEventBus Events;
    }

    /// <summary>
    /// 对局流程（**只做编排**）： OnEnter 经 IBattleRunFactory 建对局运行端口（Match Scope 全套）→ 会话建立后由 IBattleViewGroup 取件并挂视图/输入接线 → 每帧驱。
    /// </summary>
    public sealed class ProcedureBattle : ProcedureStageBase<ProcedureId, ProcedureArgs>
    {
        /// <summary>开发直入的本机服务端端点（手动启动 `Server/Apps/GameRoom`；客户端走真 KCP 拨它）。</summary>
        public const string TestHost = "127.0.0.1";
        public const int TestPort = 17777;
        /// <summary>开发直入使用的外部 Room 房间号。</summary>
        public const string TestRoomId = "Room-Test";
        /// <summary>JoinAck 等待预算（毫秒）。</summary>
        public const int JoinTimeoutMs = 10_000;

        private const string UnloadFailureTitle = "离场清理失败";
        private const string UnloadFailureMessage = "对局场景未能安全卸载，已保留房间占用。请重新启动客户端后再进入房间。";
        private const string UnloadFailureMergeKey = "battle.unload-failure";
        private const string ResourceCleanupFailureMessage = "对局资源未能安全释放，已保留房间占用。请重新启动客户端后再进入房间。";

        private readonly InputService _input;       // 输入服务
        private readonly ICameraService _camera;     // 相机服务（Cinemachine 适配器；装配根建、跨对局复用）
        private readonly IBattleViewGroupFactory _views;   // 视图组工厂（表现层实现；装订根注入）
        private readonly IMatchSessionFactory _matchSessions;
        private readonly RoomFlowLifetime _lifetime;         // 房间操作寿命（会话接管与清理通知；随流程段注入）
        private readonly bool _requireCamera;        // 缺相机 = 装配缺口（见 ctor 注释）
        private readonly IBattleRunFactory _runs;    // 对局运行工厂（Battle 域产物；流程不构造 Match/Battle 会话）
        private readonly IBattlePresentationFlow _pages; // 可空：不接入页面流。
        private readonly IEventBus _events;

        internal int ActiveMapId { get; private set; }
        private readonly BattleSceneGroup _battleScenes;
        private readonly LocalBattleFlow _offlineTraining;
        private readonly FeedbackService _feedback;  // 开局入场加载遮罩（可空 = 测试装配不接 UI）

        private IMatchJoin _pendingJoin;             // 进房建连在途句柄（OnUpdate 驱动传输泵；JoinAck 后清零）
        private IBattleRun _run;                     // 对局运行端口（Battle 域实现；流程唯一状态入口）

        /// <summary>视图域（经运行端口消费——Battle 阶段不直接持有生命周期）。</summary>
        private IBattleViewGroup _rig => _run?.View;

        internal ProcedureBattle(in ProcedureBattleDeps deps)
            : base(deps.RootToken)
        {
            _input = deps.Input;
            _camera = deps.Camera;
            _views = deps.Views ?? throw new ArgumentNullException(nameof(deps.Views));
            _matchSessions = deps.MatchSessions;
            _lifetime = deps.Lifetime ?? throw new ArgumentNullException(nameof(deps.Lifetime));
            _requireCamera = deps.RequireCamera;
            _runs = deps.Runs ?? throw new ArgumentNullException(nameof(deps.Runs));
            _pages = deps.Pages;
            _events = deps.Events;
            _battleScenes = new BattleSceneGroup(deps.Scenes, deps.Maps, deps.Feedback);
            _feedback = deps.Feedback;
            if (deps.OfflineTraining != null)
            {
                if (deps.Views is not IOfflineBattleViewGroupFactory viewFactory)
                    throw new ArgumentException("本地对局需要支持离线视图的战斗视图工厂", nameof(deps.Views));
                _offlineTraining = new LocalBattleFlow(deps.OfflineTraining, viewFactory, _battleScenes,
                    deps.Input, deps.Pages, deps.Feedback, deps.RequireCamera ? (Func<bool>)CameraReady : null, _lifetime);
            }
        }

        protected override void RunAsync(IStageHost<ProcedureId, ProcedureArgs> m, in ProcedureArgs req, CancellationToken ct)
        {
            if (req.LocalBattle is { } localBattle)
            {
                RunLocalAsync(m, localBattle, req.RoomOperation, ct).ForgetLogged(nameof(ProcedureBattle));
                return;
            }

            if (req.RoomOperation is { } operation)
            {
                if (!_lifetime.TryConsumeOnline(operation, out MetaJoin join))
                {
                    if (!RootToken.IsCancellationRequested) m.Request(ProcedureId.Main);
                    return;
                }
                RunOnlineAsync(m, operation, join.Host, join.Port, join.RoomId, join.Ticket,
                    testRoom: false, ct).ForgetLogged(nameof(ProcedureBattle));
                return;
            }

            // 唯一免票据入口：开发装配的本地测试直入，用同一寿命句柄走正常消费与收尾。
            if (req.TestRoom && DevBuildFacts.IsDevelopment)
            {
                if (_lifetime.IsBusy)
                {
                    var busy = new InvalidOperationException("房间操作进行中，拒绝本地测试直入");
                    Fail(m, busy, nameof(RunAsync));
                    m.Request(ProcedureId.Error, new ProcedureArgs(busy));
                    return;
                }

                RoomFlowOperation local;
                try { local = _lifetime.Begin(); }
                catch (OperationCanceledException) { return; }

                local.MarkQueuedOnline(new MetaJoin(TestHost, TestPort, TestRoomId, "local-room-test-marker"));
                if (!_lifetime.TryConsumeOnline(local, out MetaJoin localJoin))
                {
                    if (!RootToken.IsCancellationRequested) m.Request(ProcedureId.Main);
                    return;
                }
                RunOnlineAsync(m, local, localJoin.Host, localJoin.Port, localJoin.RoomId, localJoin.Ticket,
                    testRoom: true, ct).ForgetLogged(nameof(ProcedureBattle));
                return;
            }

            // 正式包拒绝测试身份；无票据一律显式失败，不退化成 fake。
            var ex = new InvalidOperationException(req.TestRoom
                ? "正式构建拒绝以测试身份进房——真实进房走 Meta 票据（框架先行 §6；上云批C）"
                : "无 Meta 票据：本地测试请用 request enter（Room-Test）；真 KCP 请走本地全链或云端房间");
            Fail(m, ex, nameof(RunAsync));
            m.Request(ProcedureId.Error, new ProcedureArgs(ex));
        }

        private async UniTask RunLocalAsync(IStageHost<ProcedureId, ProcedureArgs> m, LocalBattleRequest request,
            RoomFlowOperation operation, CancellationToken ct)
        {
            if (!_lifetime.TryConsumeLocal(operation))
            {
                if (!ct.IsCancellationRequested) m.Request(ProcedureId.Main);
                return;
            }

            ProcedureId next = ProcedureId.Main;
            ProcedureArgs nextArgs = default;
            try
            {
                operation.MarkRecoveryGeneration(_pages?.RecoveryGeneration ?? long.MinValue);
                if (_offlineTraining == null) throw new InvalidOperationException("未装配本地对局");
                await _offlineTraining.RunAsync(request, operation, ct, RootToken);
            }
            catch (ClientErrorException ex) when (ex.Kind == ErrorKind.Recoverable)
            {
                Log.Warning($"[Battle] 无法进入本地对局：{ex.Message}", GameLogTags.Battle);
                operation.MarkRoomFailure("无法进入本地对局", "本地对局准备未能完成，请重试");
            }
            catch (Exception ex)
            {
                operation.SuppressRecovery();
                Fail(m, ex, nameof(RunLocalAsync));
                next = ProcedureId.Error;
                nextArgs = new ProcedureArgs(ex);
            }

            if (!operation.CleanupFailed) _lifetime.NotifyCleaned(operation);
            if (!ct.IsCancellationRequested) m.Request(next, nextArgs);
        }

        /// <summary>联机整局编排：建连等 JoinAck → 视图与运行端口 → 激活/战斗 → 清理与卸载。</summary>
        private async UniTask RunOnlineAsync(IStageHost<ProcedureId, ProcedureArgs> m, RoomFlowOperation operation,
            string host, int port, string roomId, string token, bool testRoom, CancellationToken ct)
        {
            ProcedureId? next = null;
            ProcedureArgs nextArgs = default;
            bool completed = false;
            LiteProtocol.Proto.MatchEnded matchResult = null;
            int localPlayerId = -1;
            IMatchSession matchSession = null;
            IBattleViewGroup rig = null;
            CancellationTokenSource workCts = null;
            bool joined = false;

            // ① 进房建连（等 JoinAck；失败/取消回 Main，不进 Error，不触场景卸载）
            {
                using var loading = _feedback?.BeginLoading("正在进入房间…");
                CancellationToken loadingToken = _feedback?.LoadingToken ?? CancellationToken.None;
                using CancellationTokenSource joinCts =
                    CancellationTokenSource.CreateLinkedTokenSource(ct, loadingToken, operation.Token);
                try
                {
                    joinCts.Token.ThrowIfCancellationRequested();
                    if (_matchSessions == null) throw new InvalidOperationException("未装配联机会话工厂");
                    matchSession = _matchSessions.Create(host, port, roomId, token, testRoom);
                    _pendingJoin = matchSession;

                    await WaitJoined(matchSession, joinCts.Token);
                    joinCts.Token.ThrowIfCancellationRequested();
                    Log.Info("[Battle] joined (JoinAck)", GameLogTags.Battle);

                    _pendingJoin = null;
                    if (testRoom && matchSession.Client.IsOwner)
                        matchSession.Client.SendStartMatchRequest();
                    joined = true;
                }
                catch (OperationCanceledException)
                {
                    if (!ct.IsCancellationRequested && !operation.Token.IsCancellationRequested)
                    {
                        if (loadingToken.IsCancellationRequested)
                            Log.Info("[Battle] 进入房间已取消（加载面 Back）", LogTag.Procedure);
                        else
                        {
                            operation.MarkRoomFailure("进入房间失败", "Join 未完成（超时或会话取消）");
                            Log.Warning("[Battle] Join 未完成，清理后回 Main", LogTag.Procedure);
                        }
                        next = ProcedureId.Main;
                    }
                }
                catch (Exception ex)
                {
                    if (!joinCts.IsCancellationRequested)
                    {
                        operation.MarkRoomFailure("进入房间失败", ex.Message);
                        Log.Warning($"[Battle] 进入房间失败，清理后回 Main:{ex.Message}", LogTag.Procedure);
                        next = ProcedureId.Main;
                    }
                }
                finally
                {
                    _pendingJoin = null;
                }
            }

            // ② 进房成功：建视图与运行端口、等开局与结束
            if (joined)
            {
                try
                {
                    operation.MarkRecoveryGeneration(_pages?.RecoveryGeneration ?? long.MinValue);
                    workCts = CancellationTokenSource.CreateLinkedTokenSource(ct, operation.Token);
                    CancellationToken workToken = workCts.Token;

                    rig = _views.Create(matchSession.Scope, null);
                    await rig.LoadAsync(workToken);

                    _run = _runs.Create(matchSession);
                    _run.AttachView(rig);
                    rig = null;
                    Log.Info("context-created (Match Scope built)", GameLogTags.Battle);

                    bool started = await _run.WaitStartedOrEndedAsync(workToken);
                    if (!started)
                    {
                        Log.Info("room aborted before start (MatchEnded arrived before StartGame)", GameLogTags.Battle);
                    }
                    else if (_run.HasSimulation)
                    {
                        await ActivateBattleViewAsync(_run, workToken);
                    }
                    else
                    {
                        Log.Warning("StartGame 未建立解读世界（玩法数据身份不符/被拒）——跳过视图建立，按会话失败收尾", GameLogTags.Battle);
                    }

                    BattleRunOutcome outcome = await WaitEnded(_run, workToken);
                    Log.Info($"ended reason={outcome} reconciles={_run.ReconcileCount}", GameLogTags.Battle);
                    completed = outcome == BattleRunOutcome.Completed;
                    matchResult = _run.MatchResult;
                    localPlayerId = _run.PlayerId;
                    next = ProcedureId.Main;
                }
                catch (OperationCanceledException)
                {
                    // 宿主关闭/操作失效/流程被打断：下方统一收尾，不流转。
                }
                catch (Exception ex)
                {
                    ErrorKind kind = ErrorRecoveryService.Classify(ex);
                    bool fatal = kind == ErrorKind.Fatal
                        || kind == ErrorKind.Compatibility
                        || kind == ErrorKind.Security;
                    if (fatal)
                    {
                        Fail(m, ex, nameof(RunOnlineAsync));
                        next = ProcedureId.Error;
                        nextArgs = new ProcedureArgs(ex);
                    }
                    else
                    {
                        Log.Error($"[Battle] 对局准备失败（{kind}），清理后回 Main:{ex.Message}", GameLogTags.Battle);
                        operation.MarkRoomFailure("对局准备失败", "本局准备未能完成，已清理资源，请重试");
                        next = ProcedureId.Main;
                    }
                }
            }

            var cleanup = new BattleCleanup();
            bool resourceCleanupFailed = false;

            // 关闭序：操作清理通知 → 输入接线 → 视图 → 运行端口 → Match → 场景 → CTS。
            if (!operation.CleanupDone)
                Cleanup(() => _lifetime.BeginCleanup(operation), nameof(RoomFlowLifetime.BeginCleanup));
            ReleaseBattleResources(ref rig, ref matchSession, Cleanup);

            if (resourceCleanupFailed)
            {
                operation.SuppressRecovery();
                next = ProcedureId.Main;
                nextArgs = default;
            }
            if (next.HasValue) Cleanup(() => m.Request(next.Value, nextArgs), nameof(m.Request));

            // 必要场景卸载必须 await 完成后再 NotifyCleaned；只有未进入对局或宿主关闭才跳过卸载。
            bool unloadFailed = false;
            if (joined && !RootToken.IsCancellationRequested)
            {
                try
                {
                    await _battleScenes.UnloadAsync(RootToken);
                }
                catch (Exception ex)
                {
                    unloadFailed = true;
                    cleanup.Record(nameof(BattleSceneGroup.UnloadAsync), ex);
                    cleanup.Try(() => Log.Error(
                        $"[Battle] 离场必要场景卸载失败，保留操作占用:{ex.Message}", LogTag.Scene), nameof(Log.Error));
                }
            }
            CancellationTokenSource finishedWork = workCts;
            workCts = null;
            Cleanup(() => finishedWork?.Dispose(), nameof(CancellationTokenSource));

            if (unloadFailed || resourceCleanupFailed)
            {
                _lifetime.NotifyCleanupFailed(operation);
                string message = resourceCleanupFailed ? ResourceCleanupFailureMessage : UnloadFailureMessage;
                try
                {
                    Exception feedbackFailure = await ShowCleanupFailureAsync(message);
                    if (feedbackFailure != null) cleanup.Record(nameof(FeedbackService), feedbackFailure);
                }
                catch (Exception feedbackFailure)
                {
                    cleanup.Record(nameof(FeedbackService), feedbackFailure);
                }
                if (resourceCleanupFailed) cleanup.ThrowIfFailed();
                return;
            }

            if (joined)
            {
                if (next == ProcedureId.Error)
                {
                    operation.SuppressRecovery();
                }
                else
                {
                    operation.MarkBattleOutcome(next == ProcedureId.Main && completed,
                        next == ProcedureId.Main ? matchResult : null,
                        next == ProcedureId.Main ? localPlayerId : -1);
                }
            }

            if (!operation.CleanupDone) _lifetime.NotifyCleaned(operation);

            void Cleanup(Action release, string resource)
            {
                if (!cleanup.Try(release, resource)) resourceCleanupFailed = true;
            }
        }

        /// <summary>场景就绪后激活视图；先释放加载遮罩，再关闭房间页。</summary>
        private async UniTask ActivateBattleViewAsync(IBattleRun run, CancellationToken ct)
        {
            FeedbackService.LoadingScope entry = _feedback?.BeginLoading("正在进入对局…") ?? default;
            try
            {
                ActiveMapId = run.MapId;
                if (_events != null && !_events.IsDisposed)
                    _events.Publish(new BattleMapLoadedEvent(run.MapId));
                await _battleScenes.LoadAsync(run.MapId, ct);
                // 相机缺失 = 装配缺口（场景没配 vcam / 没切到玩法场景）：不静默降级成"跑得动但看不见"
                // 的对局，在开打前显性失败——vcam 随 Rig 场景，故硬门必须在场景就位之后裁决。
                if (_requireCamera && !CameraReady())
                    throw new InvalidOperationException(
                        "对局相机未就绪：场景里没有接上的 CinemachineVirtualCamera"
                        + "（相机配置归场景——确认已切到配了 vcam 的玩法场景）");
                run.ActivateView(openBattleMenu: () => _pages?.OpenBattleSettings());
                _pages?.EnableBattleMenuBack();       // 对局中"ESC＝菜单"（与 HUD 菜单钮同源）
            }
            finally { entry.Dispose(); }              // 视图建成才收遮罩；失败路径遮罩一并收（异常走 Error）

            // **先收加载系统面，再关房间页**：反序（先关 Bottom 房间页、后关 System 加载面）会让 房间页关闭卡在被加载面挡住的模态队列里，整局留着全屏阻断、人物移不动 （实测日志 Form[13]/Form[202] 直到对局结束 1529/1540 才关闭）。
            _pages?.CloseRoomIfOpen();
        }

        /// <summary>
        /// 相机是否真的就绪（"有服务"不等于"接上了 vcam"——服务常驻，vcam 随场景）。
        /// </summary>
        private bool CameraReady()
        {
            if (_camera == null) return false;
            return _camera.EnsureReady();
        }

        /// <summary>先摘本阶段所有权，再按原顺序尝试释放；回调重入不再取得正在关闭的运行端口。</summary>
        private void ReleaseBattleResources(ref IBattleViewGroup rig, ref IMatchSession matchSession,
            Action<Action, string> cleanup)
        {
            IBattleViewGroup pendingView = rig;
            rig = null;
            IBattleRun run = _run;
            _run = null;
            IMatchSession session = matchSession;
            matchSession = null;

            cleanup(() => pendingView?.Dispose(), nameof(IBattleViewGroup));
            DetachView(run, cleanup);
            cleanup(() => run?.Dispose(), nameof(IBattleRun));
            cleanup(() => session?.Dispose(), nameof(IMatchSession));
        }

        /// <summary>独立尝试摘会话门面、菜单 Back、输入状态与视图；一项失败不跳过后续解绑。</summary>
        private void DetachView(IBattleRun run, Action<Action, string> cleanup)
        {
            cleanup(() => _pages?.DisableBattleMenuBack(), nameof(IBattlePresentationFlow.DisableBattleMenuBack));
            cleanup(() => _input?.Reset(), nameof(InputService.Reset));
            cleanup(() => run?.DetachView(), nameof(IBattleRun.DetachView));
        }

        /// <summary>清理失败保留占用与未卸场景；只展示停机反馈，不通知完成或切入 Error。</summary>
        private async UniTask<Exception> ShowCleanupFailureAsync(string message)
        {
            Log.Error($"[Battle] 离场清理失败，保留占用；未卸场景=[{_battleScenes.DescribeOwnedScenes()}]", LogTag.Scene);
            if (!RootToken.IsCancellationRequested && _feedback != null)
            {
                try
                {
                    await _feedback.ShowErrorAsync(UnloadFailureTitle, message,
                        retryable: false, mergeKey: UnloadFailureMergeKey, ct: RootToken);
                }
                catch (OperationCanceledException)
                {
                }
                catch (Exception feedbackError)
                {
                    Log.Error($"[Battle] 清理失败反馈未完成:{feedbackError.Message}", GameLogTags.Battle);
                    return feedbackError;
                }
            }
            else if (_feedback == null)
            {
                Log.Error("[Battle] 清理失败且未接线 FeedbackService：需重新启动客户端", GameLogTags.Battle);
            }
            return null;
        }

        public override void OnUpdate(IStageHost<ProcedureId, ProcedureArgs> m, float elapseSeconds)
        {
            _offlineTraining?.Tick(elapseSeconds);
            if (_offlineTraining is { IsActive: true }) return;

            IMatchJoin pendingJoin = _pendingJoin;
            if (pendingJoin != null)
            {
                pendingJoin.TickIncoming();
                pendingJoin.TickOutgoing();
                return;
            }

            if (_run == null) return;

            // ① 渲染帧采样（上下文门在此裁决：登记源任一成立 → 本帧输入为空，见 InputService）。
            _rig?.TickPreSample();

            // ② 运行端口推进：瞄准世界注入 → 输入采样 → 网络双泵/上行/预测/表现视图（唯一驱动入口）。
            _run.Tick(elapseSeconds, _input);
            _rig?.Tick(elapseSeconds);
        }

        private static UniTask WaitJoined(IMatchJoin join, CancellationToken ct)
            => StageSignal.Wait<JoinAck>(
                h => join.Joined += h,
                h => join.Joined -= h,
                alreadyDone: false,
                ct,
                timeoutMs: JoinTimeoutMs);

        /// <summary>等对局结束（Ended 恰好一次；ct 打断 = 宿主关闭路径）。</summary>
        private static UniTask<BattleRunOutcome> WaitEnded(IBattleRun run, CancellationToken ct)
            => StageSignal.WaitValue<BattleRunOutcome>(
                h => run.Ended += h,
                h => run.Ended -= h,
                earlyResult: () => run.Outcome,
                ct);
    }
}
