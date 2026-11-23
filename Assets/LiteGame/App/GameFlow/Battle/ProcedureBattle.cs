using LiteGame.App.Contracts.Diagnostics;
using LiteGame.Battle.World.Camera.Presentation;
using LiteGame.Battle.Combat.Commands.Logic;
using LiteGame.Battle.Combat.Input.Logic;
using LiteGame.Battle.World.Map.Logic.Contracts;
using LiteGame.Battle.Session.Entry.Logic.Contracts;
using LiteGame.Battle.Session.Local.Logic;
using LiteGame.Battle.Session.Local.Logic.Contracts;
using LiteGame.Battle.Session.Logic;
using LiteGame.Battle.Session.Logic.Contracts;
using LiteGame.Battle.Session.Online.Logic.Contracts;
using LiteGame.Battle.Session.Online.Logic.Room;
using LiteGame.Battle.World.View.Presentation.Assembly;
using LiteGame.App.Contracts.BattleLifecycle;
using LiteGame.App.GameFlow.Stages;
using LiteGame.App.GameFlow.Recovery;
using System;
using System.Threading;
using Cysharp.Threading.Tasks;
using LiteFramework;
using LiteGame.HotFramework.UI.Feedback;
using LiteSim;
using LiteSim.Determinism;
using UnityEngine;
using LiteGame;


using LiteGame.App.Startup.Development;
using LiteFramework.Core.Errors;
using LiteFramework.Core.Fsm;
using LiteFramework.Core.Logging;
using LiteFramework.Core.Scope;
using LiteFramework.Hosting.Recovery;
using LiteFramework.Services.Scene;
using LiteFramework.Adapters.Unity.Async;


namespace LiteGame.App.GameFlow.Battle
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

    /// <summary>
    /// 对局流程（**只做编排**）： OnEnter 经 IBattleRunFactory 建对局运行端口（Match Scope 全套）→ 会话建立后由 IBattleViewGroup 取件并挂视图/输入接线 → 每帧驱。
    /// </summary>
    public sealed class ProcedureBattle : ProcedureStageBase<ProcedureId, ProcedureArgs>
    {
        private const string UnloadFailureTitle = "离场清理失败";
        private const string UnloadFailureMessage = "对局场景未能安全卸载，已保留房间占用。请重新启动客户端后再进入房间。";
        private const string UnloadFailureMergeKey = "battle.unload-failure";
        private const string ResourceCleanupFailureMessage = "对局资源未能安全释放，已保留房间占用。请重新启动客户端后再进入房间。";

        private readonly InputService _input;       // 输入服务
        private readonly ICameraService _camera;     // 相机服务（Cinemachine 适配器；装配根建、跨对局复用）
        private readonly IBattleViewGroupFactory _views;   // 视图组工厂（表现层实现；装订根注入）
        private readonly IRoomSessionBridge _roomSession;   // 房间会话门面装订口（适配器实现；房主开局批）
        private readonly RoomFlowLifetime _lifetime;         // 房间操作寿命（会话接管与清理通知；随流程段注入）
        private readonly bool _requireCamera;        // 缺相机 = 装配缺口（见 ctor 注释）
        private readonly IBattleRunFactory _runs;    // 对局运行工厂（Battle 域产物；流程不构造 Match/Battle 会话）
        private readonly IBattlePresentationFlow _pages; // 可空：不接入页面流。
        private readonly BattleSceneGroup _battleScenes;
        private readonly OfflineTrainingFlow _offlineTraining;
        private readonly FeedbackService _feedback;  // 开局入场加载遮罩（可空 = 测试装配不接 UI）
        private readonly global::LiteGame.Battle.Session.Local.Logic.Contracts.IDevSession _devSession;     // 开发会话端口（dev 投影读本局规则；可空 = 测试装配）

        private IBattleRun _run;                     // 对局运行端口（Battle 域实现；流程唯一状态入口）

        /// <summary>视图域（经运行端口消费——Battle 阶段不直接持有生命周期）。</summary>
        private IBattleViewGroup _rig => _run?.View;
        private ClientScope _account;

        /// <summary>
        /// 上下文门是登记进服务的具名拦截源（`ui.modal` 由装配根登记），流程只负责本局的设备源与 清派发状态（《角色状态与动作专项设计》§3"输入三件"）。
        /// </summary>
        /// <param name="input">输入服务（装配根注册的跨对局实例）。**流程不持"UI 是否拦截"这类判断**：
        /// <param name="camera">相机服务（Cinemachine 适配器，装配根建，**跨场景常驻**）。**相机构图归
        /// <param name="requireCamera">缺相机时是否拒绝对局。**装配根按场景是否配了虚拟相机决定**：
        /// <param name="views">视图组工厂（表现层实现；本流程只认端口——不持有视图装配件类型）。</param>
        /// <param name="roomSession">房间会话门面装订口（房间会话适配器实现；房主开局批）。</param>
        internal ProcedureBattle(InputService input, ICameraService camera, IBattleCommands commands,
            IBattleViewGroupFactory views, IRoomSessionBridge roomSession, RoomFlowLifetime lifetime,
            CancellationToken rootToken = default, bool requireCamera = false,
            IBattleRunFactory runs = null, IBattlePresentationFlow pages = null,
            ISceneService scenes = null, IMapProvider maps = null, FeedbackService feedback = null,
            global::LiteGame.Battle.Session.Local.Logic.Contracts.IDevSession devSession = null, OfflineTrainingFactory offlineTraining = null)
            : base(rootToken)
        {
            _input = input;
            _camera = camera;
            if (commands == null) throw new ArgumentNullException(nameof(commands));
            _views = views ?? throw new ArgumentNullException(nameof(views));
            _roomSession = roomSession ?? throw new ArgumentNullException(nameof(roomSession));
            _lifetime = lifetime ?? throw new ArgumentNullException(nameof(lifetime));
            _requireCamera = requireCamera;
            _runs = runs ?? throw new ArgumentNullException(nameof(runs));
            _pages = pages;
            _battleScenes = new BattleSceneGroup(scenes, maps, feedback);
            _feedback = feedback;
            _devSession = devSession ?? NullDevSession.Instance;   // 发布/测试装配 = 全关端口
            if (offlineTraining != null)
            {
                if (views is not IOfflineBattleViewGroupFactory viewFactory)
                    throw new ArgumentException("本地对局需要支持离线视图的战斗视图工厂", nameof(views));
                _offlineTraining = new OfflineTrainingFlow(offlineTraining, viewFactory, _battleScenes,
                    input, pages, feedback, requireCamera ? (Func<bool>)CameraReady : null, _lifetime);
            }
        }

        protected override void RunAsync(IStageHost<ProcedureId, ProcedureArgs> m, in ProcedureArgs req, CancellationToken ct)
        {
            if (req.LocalBattle is { } localBattle)
                RunLocalAsync(m, localBattle, req.RoomOperation, ct).ForgetLogged(nameof(ProcedureBattle));
            else
                RunAsyncCore(m, req.RoomOperation, ct).ForgetLogged(nameof(ProcedureBattle));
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

        /// <summary>async 方法不能带 <c>in</c> 参数（CS1988）——payload 在转发处取值，async 体只收所需字段。</summary>
        private async UniTask RunAsyncCore(IStageHost<ProcedureId, ProcedureArgs> m, RoomFlowOperation operation,
            CancellationToken ct)
        {
            ProcedureId? next = null;
            ProcedureArgs nextArgs = default;
            bool completed = false;                                       // 正常结束（MatchEnded 冻结结果在）——结算页判据
            LiteProtocol.Proto.MatchEnded matchResult = null;
            int localPlayerId = -1;
            IMatchSession matchSession = null;
            IBattleViewGroup rig = null;          // 未移交运行端口前由本方法持有（异常路径显式释放）
            CancellationTokenSource workCts = null;
            bool tookSession = false;
            try
            {
                operation = operation ?? throw new InvalidOperationException("Battle 阶段缺少房间操作句柄（必须由 Match 排入同一操作）");
                if (!_lifetime.TryTakeSession(operation, out matchSession))
                {
                    // 操作已失效/未排队：不建 run/view，待接管会话仍归 Lifetime；宿主未取消时安全点回 Main。
                    if (!RootToken.IsCancellationRequested && !ct.IsCancellationRequested)
                        next = ProcedureId.Main;
                }
                else
                {
                    tookSession = true;
                    operation.MarkRecoveryGeneration(_pages?.RecoveryGeneration ?? long.MinValue);
                    _account = matchSession.Scope;
                    workCts = CancellationTokenSource.CreateLinkedTokenSource(ct, operation.Token);
                    CancellationToken workToken = workCts.Token;   // 本局异步工作令牌（宿主取消 ∪ 操作失效）

                    // 视图域：工厂建视图组（表现层装配点：自有 BattleView 作用域 + 视图根 + 资源取件；缺角色资源＝无角色视图）。
                    rig = _views.Create(_account, null);
                    await rig.LoadAsync(workToken);

                    // 对局运行端口（Battle 域构造 Match/Battle 会话；流程不认战斗域内部件）。
                    _run = _runs.Create(matchSession);
                    _run.AttachView(rig);                // 视图域归运行端口持有（拆除由会话统一逆序）
                    rig = null;                           // 所有权已移交：finally 不再重复释放
                    _roomSession.BindSession(_run.RoomSession);   // 候战门面随阶段装订，开局后的视图与导航仍由本阶段推进。
                    Log.Info("context-created (Match Scope built)", GameLogTags.Battle);

                    bool started = await _run.WaitStartedOrEndedAsync(workToken);   // Sim 就绪 = 视图可建（BattleEntityView 要读预测态）
                    if (!started)
                    {
                        // 未开局即散场（等待超时/运维关闭/排空——MatchEnded 先于 StartGame 到达）：
                        // 跳过视图建立，经下方 WaitEnded 的 earlyResult 立即收尾（回 Main；房间页由页面流替换回大厅）。
                        Log.Info("room aborted before start (MatchEnded arrived before StartGame)", GameLogTags.Battle);
                    }
                    else if (_run.HasSimulation)
                    {
                        await ActivateBattleViewAsync(_run, workToken);
                    }
                    else
                    {
                        // **StartGame 被拒**（批 E：玩法数据身份不符——运行端口上游已 End(SessionFailed)）： BattleEntityView 构造要读预测态，无 Sim 进 Attach 必炸——按会话失败收尾，不把"数据分叉拒局"变成错误态。
                        Log.Warning("StartGame 未建立解读世界（玩法数据身份不符/被拒）——跳过视图建立，按会话失败收尾", GameLogTags.Battle);
                    }

                    BattleRunOutcome outcome = await WaitEnded(_run, workToken);
                    Log.Info($"ended reason={outcome} reconciles={_run.ReconcileCount}", GameLogTags.Battle);
                    completed = outcome == BattleRunOutcome.Completed;
                    matchResult = _run.MatchResult;              // 冻结结果（运行端口读口 → 结算页数据源；批C-④）
                    localPlayerId = _run.PlayerId;
                    next = ProcedureId.Main;              // 会话失败也回 Main（日志已留痕）
                }
            }
            catch (OperationCanceledException)
            {
                // 宿主关闭/操作失效/流程被打断：finally 收尾，不流转。
            }
            catch (Exception ex)
            {
                // 分类在抛出点声明：场景加载失败已标 Recoverable；未标记的程序员/装配错误仍为 Fatal。
                ErrorKind kind = ErrorRecoveryService.Classify(ex);
                bool fatal = kind == ErrorKind.Fatal
                    || kind == ErrorKind.Compatibility
                    || kind == ErrorKind.Security;
                if (fatal)
                {
                    Fail(m, ex, nameof(RunAsyncCore));
                    next = ProcedureId.Error;
                    nextArgs = new ProcedureArgs(ex);
                }
                else
                {
                    Log.Error($"[Battle] 对局准备失败（{kind}），清理后回 Main:{ex.Message}", GameLogTags.Battle);
                    if (tookSession && operation != null)
                        operation.MarkRoomFailure("对局准备失败", "本局准备未能完成，已清理资源，请重试");
                    next = ProcedureId.Main;
                }
            }
            var cleanup = new BattleCleanup();
            bool resourceCleanupFailed = false;

            // 关闭序：操作清理通知 → 输入接线 → 视图 → 运行端口 → Match → 场景 → CTS。
            if (operation != null && !operation.CleanupDone)
                Cleanup(() => _lifetime.BeginCleanup(operation), nameof(RoomFlowLifetime.BeginCleanup));
            ReleaseBattleResources(ref rig, ref matchSession, Cleanup);

            // 清理失败仍离开 Battle；操作占用与恢复抑制阻断下一局和结算导航。
            if (resourceCleanupFailed)
            {
                operation?.SuppressRecovery();
                next = ProcedureId.Main;
                nextArgs = default;
            }
            // 流程流转先于卸载：清理期间仍由操作占用阻断新入场，但不把阶段机钉在 Battle。
            if (next.HasValue) Cleanup(() => m.Request(next.Value, nextArgs), nameof(m.Request));

            // 必要场景卸载必须 await 完成后再 NotifyCleaned；只有宿主关闭才跳过卸载。
            bool unloadFailed = false;
            if (tookSession && !RootToken.IsCancellationRequested)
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
                if (operation != null) _lifetime.NotifyCleanupFailed(operation);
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
                // 所有释放与反馈均已尝试；附加诊断失败也不得替换首异常对象和原栈。
                if (resourceCleanupFailed) cleanup.ThrowIfFailed();
                return;                                        // 不 NotifyCleaned：清理未完成，禁止下一局入场
            }

            if (operation != null && tookSession)
            {
                if (next == ProcedureId.Error)
                {
                    // 真正的 Fatal：错误阶段自管恢复，页面流不抢写。
                    operation.SuppressRecovery();
                }
                else
                {
                    // 正常结束→结算；普通主动离房/取消→大厅。只有账号重入/宿主退出才由 SuppressRecovery 抑制。
                    operation.MarkBattleOutcome(next == ProcedureId.Main && completed,
                        next == ProcedureId.Main ? matchResult : null,
                        next == ProcedureId.Main ? localPlayerId : -1);
                }
            }

            if (operation != null && !operation.CleanupDone) _lifetime.NotifyCleaned(operation);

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
            _account = null;

            cleanup(() => pendingView?.Dispose(), nameof(IBattleViewGroup));
            DetachView(run, cleanup);
            cleanup(() => run?.Dispose(), nameof(IBattleRun));
            cleanup(() => session?.Dispose(), nameof(IMatchSession));
        }

        /// <summary>独立尝试摘会话门面、菜单 Back、输入状态与视图；一项失败不跳过后续解绑。</summary>
        private void DetachView(IBattleRun run, Action<Action, string> cleanup)
        {
            cleanup(_roomSession.UnbindSession, nameof(IRoomSessionBridge));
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
            if (_offlineTraining is { IsActive: true } || _run == null) return;

            // 主动离场热键（开发入口）：Leave → Ended(Leave) → 收尾回 Main。
            if (_devSession.TakeExitRequest())                                              // GM 面板退出：离场并关模式（读即清）
            {
                _devSession.SetActive(false);
                _run.Leave();
            }

            // Leave() 会在本调用栈内同步走完 Ended → finally 收尾（_run 置空）——
            // 上面的顶门检过后本帧仍可能已被拆空，此处必须复检，否则本帧余下驱动面读空引用。
            if (_run == null) return;

            // ① 渲染帧采样（上下文门在此裁决：登记源任一成立 → 本帧输入为空，见 InputService）。
            _rig?.TickPreSample();

            // ② 运行端口推进：瞄准世界注入 → 输入采样 → 网络双泵/上行/预测/表现视图（唯一驱动入口）。
            //    世界所有权归运行端口——设备源不缓存权威状态（否则是与裁决不同帧的陈旧世界）。
            _run.Tick(elapseSeconds, _input);
            _rig?.Tick(elapseSeconds);            // ③ 视图消费者（动画/准心/HUD/激光/飘字/瞄准相机）——权威已应用
        }

        /// <summary>等对局结束（Ended 恰好一次；ct 打断 = 宿主关闭路径）。</summary>
        private static UniTask<BattleRunOutcome> WaitEnded(IBattleRun run, CancellationToken ct)
            => StageSignal.WaitValue<BattleRunOutcome>(
                h => run.Ended += h,
                h => run.Ended -= h,
                earlyResult: () => run.Outcome,
                ct);
    }
}
