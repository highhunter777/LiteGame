using System;
using System.Threading;
using Cysharp.Threading.Tasks;
using LiteFramework.Core.Errors;
using LiteFramework.Services.UI.Feedback;
using LiteGame.Battle.Input;
using LiteGame.Battle.View.Assembly;
using LiteGame.Modules.Config;

namespace LiteGame.Battle.Session.Runtime
{
    internal sealed class OfflineTrainingRequest
    {
        public Func<CancellationToken, UniTask> PreparePages { get; }
        public Func<CancellationToken, UniTask> ReturnToMenu { get; }

        public OfflineTrainingRequest(Func<CancellationToken, UniTask> preparePages,
            Func<CancellationToken, UniTask> returnToMenu)
        {
            PreparePages = preparePages ?? throw new ArgumentNullException(nameof(preparePages));
            ReturnToMenu = returnToMenu ?? throw new ArgumentNullException(nameof(returnToMenu));
        }
    }

    internal sealed class OfflineTrainingFlow
    {
        private readonly OfflineTrainingFactory _sessions;
        private readonly BattleViewGroupFactory _views;
        private readonly BattleSceneGroup _scenes;
        private readonly InputService _input;
        private readonly IBattlePresentationFlow _pages;
        private readonly FeedbackService _feedback;
        private readonly Func<bool> _cameraReady;

        private CancellationTokenSource _activeWork;
        private CancellationTokenSource _leave;
        private Exception _tickFailure;
        private OfflineTrainingSession _runningSession;
        private IOfflineBattleViewGroup _runningView;

        public bool IsActive => _activeWork != null;

        public OfflineTrainingFlow(OfflineTrainingFactory sessions, BattleViewGroupFactory views,
            BattleSceneGroup scenes, InputService input, IBattlePresentationFlow pages,
            FeedbackService feedback, Func<bool> cameraReady)
        {
            _sessions = sessions ?? throw new ArgumentNullException(nameof(sessions));
            _views = views;
            _scenes = scenes;
            _input = input ?? throw new ArgumentNullException(nameof(input));
            _pages = pages;
            _feedback = feedback;
            _cameraReady = cameraReady;
        }

        public async UniTask RunAsync(OfflineTrainingRequest request, CancellationToken stageToken,
            CancellationToken rootToken)
        {
            if (IsActive || _scenes.HasOwnedScenes)
                throw new InvalidOperationException("上一次战斗尚未释放场景");
            stageToken.ThrowIfCancellationRequested();
            using var leave = new CancellationTokenSource();
            using var work = CancellationTokenSource.CreateLinkedTokenSource(stageToken, leave.Token);
            _activeWork = work;
            OfflineTrainingSession session = null;
            IOfflineBattleViewGroup view = null;
            bool menuBackEnabled = false;
            var cleanup = new BattleCleanup();
            Exception runFailure = null;
            try
            {
                await request.PreparePages(work.Token);
                work.Token.ThrowIfCancellationRequested();
                using (_feedback?.BeginLoading("正在进入离线训练…") ?? default)
                {
                    session = _sessions.Create();
                    view = _views.CreateOffline(session.Scope);
                    await view.LoadAsync(work.Token);
                    await _scenes.LoadAsync(MapTableProjection.TrainingMapId, work.Token);
                    work.Token.ThrowIfCancellationRequested();
                    if (_cameraReady != null && !_cameraReady())
                        throw new InvalidOperationException("训练场景的战斗相机未就绪");

                    view.AttachOffline(session, () => _pages?.OpenBattleSettings());
                    menuBackEnabled = true;
                    _pages?.EnableBattleMenuBack();
                }

                _runningView = view;
                _runningSession = session;
                _leave = leave;
                await UniTask.WaitUntil(() => _tickFailure != null, cancellationToken: work.Token);
                throw new ClientErrorException(ErrorKind.Fatal, "离线训练运行失败", _tickFailure);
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
                _leave = null;
                _runningSession = null;
                _runningView = null;
                _tickFailure = null;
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
                if (runFailure != null)
                    cleanupFailure.Data[nameof(runFailure)] = runFailure;
                throw new ClientErrorException(ErrorKind.Fatal, "离线训练资源未能安全释放", cleanupFailure);
            }
            if (runFailure != null)
                System.Runtime.ExceptionServices.ExceptionDispatchInfo.Capture(runFailure).Throw();
            stageToken.ThrowIfCancellationRequested();
        }

        public bool TryLeave()
        {
            if (_leave is not { } leave) return false;
            leave.Cancel();
            return true;
        }

        public void Tick(float deltaSeconds)
        {
            if (_runningSession == null || _activeWork.IsCancellationRequested || _tickFailure != null) return;
            try
            {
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
