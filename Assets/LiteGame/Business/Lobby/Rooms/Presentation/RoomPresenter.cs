using System;
using System.Threading;
using Cysharp.Threading.Tasks;
using LiteFramework.Adapters.Unity;
using LiteGame.App.Contracts;
using LiteGame.App.Contracts.BattleLifecycle;
using LiteGame.Business.Account.Login.Logic.Contracts;
using LiteGame.Business.Lobby.Rooms.Logic.Contracts;
using LiteGame.HotFramework.UI.Mvp;
using LiteGame.HotFramework.UI.Runtime;

namespace LiteGame.Business.Lobby.Rooms.Presentation
{
    /// <summary>候战房间页只读视图状态快照。</summary>
    public readonly struct RoomViewState
    {
        public readonly string RoomId;
        public readonly bool StartInteractable;
        public readonly RoomWaitingSnapshot Snapshot;

        public RoomViewState(string roomId, bool startInteractable, RoomWaitingSnapshot snapshot)
        {
            RoomId = roomId;
            StartInteractable = startInteractable;
            Snapshot = snapshot;
        }
    }

    public interface IRoomPageView : IUIPageView
    {
        event Action LeaveClicked;
        event Action StartMatchClicked;
        void Render(in RoomViewState state);
        void ClearSeats();
    }

    /// <summary>候战房间页纯 C# Presenter：基于 Meta 自定义房轮询席位与开局票据，开战后再持票切入战斗服。</summary>
    public sealed class RoomPresenter : PagePresenterBase<IRoomPageView>
    {
        private const float PollIntervalSeconds = 1f;

        private readonly ILobbySession _lobby;

        private string _roomId;
        private RoomWaitingSnapshot _snapshot;
        private bool _starting;
        private bool _leaving;
        private bool _battleLaunched;
        private bool _pollPending;
        private float _pollAccum;

        public RoomPresenter(ILobbySession lobby)
        {
            _lobby = lobby ?? throw new ArgumentNullException(nameof(lobby));
        }

        protected override void OnShow(IUIData data)
        {
            _starting = false;
            _leaving = false;
            _battleLaunched = false;
            _pollPending = false;
            _pollAccum = 0f;
            _roomId = (data as RoomPageData)?.RoomId ?? string.Empty;
            _snapshot = _lobby.CurrentRoom;
            PushState();

            View.LeaveClicked += OnLeaveClicked;
            View.StartMatchClicked += OnStartMatchClicked;
            TrackUnbind(() =>
            {
                View.LeaveClicked -= OnLeaveClicked;
                View.StartMatchClicked -= OnStartMatchClicked;
            });

            PollRoom();
        }

        protected override void OnUpdate(float deltaTime)
        {
            if (IsDisposed || _leaving || _battleLaunched) return;
            _pollAccum += deltaTime;
            if (_pollAccum < PollIntervalSeconds) return;
            _pollAccum = 0f;
            PollRoom();
        }

        protected override void OnHide()
        {
            _starting = false;
            _leaving = false;
            _battleLaunched = false;
            _pollPending = false;
            View.ClearSeats();
        }

        private void PollRoom()
        {
            if (IsDisposed || _leaving || _battleLaunched || _pollPending) return;
            _pollPending = true;
            PollRoomAsync(DisplayGeneration, DisplayToken).ForgetLogged("RoomPresenter.poll");
        }

        private async UniTask PollRoomAsync(int generation, CancellationToken ct)
        {
            try
            {
                MetaCall<RoomWaitingSnapshot> result = await _lobby.RefreshRoomAsync(ct);
                if (!IsDisplayCurrent(generation) || ct.IsCancellationRequested || _leaving || _battleLaunched) return;
                if (!result.Ok) return;
                ApplySnapshot(result.Value);
            }
            catch (OperationCanceledException) when (ct.IsCancellationRequested) { }
            finally
            {
                _pollPending = false;
            }
        }

        private void OnLeaveClicked()
            => LeaveRoomAsync(DisplayGeneration, DisplayToken).ForgetLogged("RoomPresenter.leave");

        private async UniTask LeaveRoomAsync(int generation, CancellationToken ct)
        {
            if (IsDisposed || _leaving || _battleLaunched) return;
            _leaving = true;
            PushState();
            try
            {
                await _lobby.LeaveRoomAsync(ct);
            }
            catch (OperationCanceledException) when (ct.IsCancellationRequested) { return; }

            if (!IsDisplayCurrent(generation) || ct.IsCancellationRequested) return;
            Replace(PageIds.Page_Lobby);
        }

        private void OnStartMatchClicked()
            => RequestStartMatchAsync(DisplayGeneration, DisplayToken).ForgetLogged("RoomPresenter.startMatch");

        private async UniTask RequestStartMatchAsync(int generation, CancellationToken ct)
        {
            if (IsDisposed || _starting || _leaving || _battleLaunched || _snapshot?.IsOwner != true) return;
            _starting = true;
            PushState();

            try
            {
                MetaCall<RoomWaitingSnapshot> result = await _lobby.StartRoomAsync(ct);
                if (!IsDisplayCurrent(generation) || ct.IsCancellationRequested || _leaving) return;
                if (!result.Ok)
                {
                    _starting = false;
                    PushState();
                    ShowToast(Translate("UI.Room.StartDenied", result.Reason));
                    return;
                }
                ApplySnapshot(result.Value);
            }
            catch (OperationCanceledException) when (ct.IsCancellationRequested) { }
            finally
            {
                if (IsDisplayCurrent(generation) && !ct.IsCancellationRequested && !_leaving && !_battleLaunched)
                {
                    _starting = false;
                    PushState();
                }
            }
        }

        private void ApplySnapshot(RoomWaitingSnapshot snapshot)
        {
            if (snapshot == null || string.Equals(snapshot.Status, "none", StringComparison.Ordinal))
            {
                Replace(PageIds.Page_Lobby);
                return;
            }

            if (!string.IsNullOrEmpty(snapshot.RoomId))
                _roomId = snapshot.RoomId;
            _snapshot = snapshot;
            PushState();

            if (snapshot.ReadyToEnterBattle && !_battleLaunched)
            {
                _battleLaunched = true;
                BattleLaunchResult launch = _lobby.EnterStartedBattle();
                if (!launch.Ok)
                {
                    _battleLaunched = false;
                    _starting = false;
                    PushState();
                    ShowToast(Translate("UI.Room.StartDenied", launch.Reason));
                }
            }
        }

        private void PushState()
        {
            var state = new RoomViewState(_roomId, !_starting && !_leaving && !_battleLaunched, _snapshot);
            View.Render(in state);
        }
    }

    /// <summary>房间页导航数据：房号（建房/进房结果；空 = 不显房号）。</summary>
    public sealed class RoomPageData : IUIData
    {
        public readonly string RoomId;

        public RoomPageData(string roomId) => RoomId = roomId ?? string.Empty;
    }
}
