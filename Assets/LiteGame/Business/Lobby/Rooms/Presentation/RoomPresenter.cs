using System;
using System.Threading;
using Cysharp.Threading.Tasks;
using LiteFramework.Core.Event;
using LiteGame.App.Contracts.BattleLifecycle;
using LiteGame.HotFramework.UI.Runtime;
using LiteGame.HotFramework.UI.Navigation;
using LiteGame.HotFramework.UI.Pages;

namespace LiteGame.Business.Lobby.Rooms.Presentation
{
    internal interface IRoomPageView
    {
        void SetStartInteractable(bool interactable);
        void RenderWaitingRoom(RoomWaitingSnapshot snapshot);
        void ShowStartDenied(string reason);
        void ShowStartUnconfirmed();
    }

    /// <summary>候战房间页 Presenter：持有开局/离房临时态，订阅候战变更领域事件并消费只读快照与窄操作端口，驱动纯 View 渲染。</summary>
    internal sealed class RoomPresenter : IDisposable
    {
        private readonly IRoomPageView _view;
        private readonly IRoomWaitingSession _waitingSession;
        private readonly IBattleTerminator _terminator;
        private readonly Func<int, bool> _isDisplayCurrent;
        private readonly IEventSubscription _waitingChangedSub;

        private bool _starting;
        private bool _leaving;
        private bool _disposed;

        public RoomPresenter(IRoomPageView view, IRoomWaitingSession waitingSession,
            IBattleTerminator terminator, Func<int, bool> isDisplayCurrent, IEventBus events)
        {
            _view = view ?? throw new ArgumentNullException(nameof(view));
            _waitingSession = waitingSession ?? throw new ArgumentNullException(nameof(waitingSession));
            _terminator = terminator ?? throw new ArgumentNullException(nameof(terminator));
            _isDisplayCurrent = isDisplayCurrent ?? throw new ArgumentNullException(nameof(isDisplayCurrent));

            _view.SetStartInteractable(true);
            _waitingChangedSub = events?.Subscribe<RoomWaitingChangedEvent>(OnWaitingChanged);
            _view.RenderWaitingRoom(_waitingSession.Snapshot);
        }

        public void RequestLeave()
        {
            if (_disposed || _leaving) return;
            _leaving = true;
            _view.SetStartInteractable(false);
            if (_terminator.LeaveMatch()) return;
            _leaving = false;
            _view.SetStartInteractable(!_starting);
        }

        public async UniTask RequestStartMatchAsync(int generation, CancellationToken displayToken)
        {
            if (_disposed || _starting || _leaving || _waitingSession.Snapshot?.IsOwner != true) return;
            _starting = true;
            _view.SetStartInteractable(false);

            bool waitForPageClose = false;
            try
            {
                StartMatchResult result = await _waitingSession.StartMatchAsync(displayToken);
                await UniTask.SwitchToMainThread();
                if (_disposed || !_isDisplayCurrent(generation) || displayToken.IsCancellationRequested || _leaving) return;

                waitForPageClose = result.Status == StartMatchStatus.Started;
                if (_waitingSession.Snapshot == null) return;
                switch (result.Status)
                {
                    case StartMatchStatus.Rejected:
                        _view.ShowStartDenied(result.Reason);
                        break;
                    case StartMatchStatus.Busy:
                    case StartMatchStatus.Unconfirmed:
                        _view.ShowStartUnconfirmed();
                        break;
                }
            }
            catch (OperationCanceledException) when (displayToken.IsCancellationRequested) { }
            finally
            {
                await UniTask.SwitchToMainThread();
                if (!_disposed && _isDisplayCurrent(generation) && !displayToken.IsCancellationRequested && !_leaving)
                {
                    _starting = waitForPageClose;
                    _view.SetStartInteractable(!_starting);
                }
            }
        }

        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true;
            _waitingChangedSub?.Dispose();
        }

        private void OnWaitingChanged(RoomWaitingChangedEvent _)
        {
            if (!_disposed) _view.RenderWaitingRoom(_waitingSession.Snapshot);
        }
    }

    /// <summary>房间页导航数据：房号（换票结果；空 = 不显房号）。</summary>
    public sealed class RoomPageData : IUIData
    {
        public readonly string RoomId;

        public RoomPageData(string roomId) => RoomId = roomId ?? string.Empty;
    }

    public sealed class RoomPageServices : PageServices
    {
        public RoomPageServices(UINavigationController nav, UIService ui, IBattleTerminator battleTerminator,
            IRoomWaitingSession waitingSession) : base(nav, ui)
        {
            BattleTerminator = battleTerminator ?? throw new ArgumentNullException(nameof(battleTerminator));
            WaitingSession = waitingSession ?? throw new ArgumentNullException(nameof(waitingSession));
        }
        public IBattleTerminator BattleTerminator { get; }
        public IRoomWaitingSession WaitingSession { get; }
    }
}
