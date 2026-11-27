using LiteGame.Battle.Combat.Input.Logic;
using LiteGame.Battle.Session.Local.Logic;
using LiteGame.Battle.Session.Logic;
using LiteGame.Battle.World.View.Presentation.Assembly;
using System;
using System.Threading;
using Cysharp.Threading.Tasks;
using LiteFramework.Core.Errors;
using LiteGame.HotFramework.UI.Feedback;
using LiteGame.App.Contracts.BattleLifecycle;

namespace LiteGame.App.GameFlow.Battle
{
    internal sealed class LocalBattleFlow
    {
        private readonly OfflineTrainingFactory _sessions;
        private readonly IOfflineBattleViewGroupFactory _views;
        private readonly BattleSceneGroup _scenes;
        private readonly InputService _input;
        private readonly IBattlePresentationFlow _pages;
        private readonly FeedbackService _feedback;
        private readonly Func<bool> _cameraReady;
        private readonly RoomFlowLifetime _lifetime;

        private CancellationTokenSource _activeWork;
        private Exception _tickFailure;
        private OfflineTrainingSession _runningSession;
        private IOfflineBattleViewGroup _runningView;

        public bool IsActive => _activeWork != null;

        public LocalBattleFlow(OfflineTrainingFactory sessions, IOfflineBattleViewGroupFactory views,
            BattleSceneGroup scenes, InputService input, IBattlePresentationFlow pages,
            FeedbackService feedback, Func<bool> cameraReady, RoomFlowLifetime lifetime)
        {
            _sessions = sessions ?? throw new ArgumentNullException(nameof(sessions));
            _views = views ?? throw new ArgumentNullException(nameof(views));
            _scenes = scenes;
            _input = input ?? throw new ArgumentNullException(nameof(input));
            _pages = pages;
            _feedback = feedback;
            _cameraReady = cameraReady;
            _lifetime = lifetime;
        }

        public async UniTask RunAsync(LocalBattleRequest request, RoomFlowOperation operation,
            CancellationToken stageToken, CancellationToken rootToken)
        {
            if (IsActive || _scenes.HasOwnedScenes)
                throw new InvalidOperationException("上一次战斗尚未释放场景");
            using var work = CancellationTokenSource.CreateLinkedTokenSource(stageToken, operation.Token);
            _activeWork = work;
            OfflineTrainingSession session = null;
            IOfflineBattleViewGroup view = null;
            bool menuBackEnabled = false;
            var cleanup = new BattleCleanup();
            Exception runFailure = null;
            try
            {
                work.Token.ThrowIfCancellationRequested();
                if (_pages != null) await _pages.PrepareLocalBattlePagesAsync(work.Token);
                work.Token.ThrowIfCancellationRequested();
                using (_feedback?.BeginLoading("正在进入本地对局…") ?? default)
                {
                    session = _sessions.Create(request);
                    view = _views.CreateOffline(session.Scope);
                    await view.LoadAsync(work.Token);
                    work.Token.ThrowIfCancellationRequested();
                    // Unity may still finish an additive load after its waiter is canceled. Keep ownership until it settles.
                    await _scenes.LoadAsync(request.MapId, rootToken);
                    work.Token.ThrowIfCancellationRequested();
                    if (_cameraReady != null && !_cameraReady())
                        throw new InvalidOperationException("本地对局的战斗相机未就绪");

                    view.AttachOffline(session, () => _pages?.OpenBattleSettings());
                    menuBackEnabled = true;
                    _pages?.EnableBattleMenuBack();
                }

                _runningView = view;
                _runningSession = session;
                await UniTask.WaitUntil(() => _tickFailure != null || session.HasEnded,
                    cancellationToken: work.Token);
                if (_tickFailure != null)
                    throw new ClientErrorException(ErrorKind.Fatal, "本地对局运行失败", _tickFailure);
            }
            catch (OperationCanceledException) when (work.IsCancellationRequested)
            {
                // 离场与阶段取消都进入同一条释放链。
            }
            catch (Exception ex)
            {
                runFailure = ex;
            }
            finally
            {
                _runningSession = null;
                _runningView = null;
                _tickFailure = null;
                _lifetime.BeginCleanup(operation);
                cleanup.Try(work.Cancel, nameof(CancellationTokenSource));
                if (menuBackEnabled)
                    cleanup.Try(() => _pages?.DisableBattleMenuBack(), nameof(IBattlePresentationFlow.DisableBattleMenuBack));
                cleanup.Try(_input.Reset, nameof(InputService.Reset));
                cleanup.Try(() => _input.SetAimWorld(null, -1), nameof(InputService.SetAimWorld));
                cleanup.Try(() => view?.Dispose(), nameof(IOfflineBattleViewGroup));
                cleanup.Try(() => session?.Dispose(), nameof(OfflineTrainingSession));
                try
                {
                    if (!rootToken.IsCancellationRequested) await _scenes.UnloadAsync(rootToken);
                }
                catch (OperationCanceledException) when (rootToken.IsCancellationRequested) { }
                catch (Exception ex) { cleanup.Record(nameof(BattleSceneGroup.UnloadAsync), ex); }
                finally { _activeWork = null; }
            }

            try { cleanup.ThrowIfFailed(); }
            catch (Exception cleanupFailure)
            {
                _lifetime.NotifyCleanupFailed(operation);
                if (runFailure != null)
                    cleanupFailure.Data[nameof(runFailure)] = runFailure;
                throw new ClientErrorException(ErrorKind.Fatal, "本地对局资源未能安全释放", cleanupFailure);
            }
            if (runFailure != null)
                System.Runtime.ExceptionServices.ExceptionDispatchInfo.Capture(runFailure).Throw();
        }

        public void Tick(float deltaSeconds)
        {
            if (_runningSession == null || _activeWork.IsCancellationRequested || _tickFailure != null
                || _runningSession.HasEnded) return;
            try
            {
                _runningView.TickPreSample();
                _runningSession.Tick(deltaSeconds, _input);
                _runningView.Tick(deltaSeconds);
            }
            catch (Exception ex)
            {
                _tickFailure = ex;
            }
        }
    }
}
