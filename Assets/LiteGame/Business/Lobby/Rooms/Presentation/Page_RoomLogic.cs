using UnityEngine;
using UnityEngine.UI;
using LiteFramework.Services.UI.Widgets.List;
using System;
using System.Threading;
using Cysharp.Threading.Tasks;
using LiteFramework.Adapters.Unity.Async;
using LiteGame.HotFramework.UI.Pages;
using LiteGame.App.Contracts.BattleLifecycle;
using LiteFramework.Services.UI.Form;

namespace LiteGame.Business.Lobby.Rooms.Presentation
{
    /// <summary>房间页：房号展示、席位名单与等待人数、房主提前开局、离房回大厅。</summary>
    public sealed class Page_RoomLogic : PageLogicBase
    {
        [SerializeField] private Button _leaveButton;
        [SerializeField] private Button _startMatchButton;
        [SerializeField] private SimpleListView _playersList;
        [SerializeField] private Text _leaveText;
        [SerializeField] private Text _playerCountText;
        [SerializeField] private Text _roomIdText;
        [SerializeField] private Text _startMatchText;

        public override void ValidateBindings(Action<string> reportMissing)
        {
            Required(_leaveButton, nameof(_leaveButton), reportMissing);
            Required(_startMatchButton, nameof(_startMatchButton), reportMissing);
            RequiredList<RoomSeatRow>(_playersList, nameof(_playersList), reportMissing);
            Required(_leaveText, nameof(_leaveText), reportMissing);
            Required(_playerCountText, nameof(_playerCountText), reportMissing);
            Required(_roomIdText, nameof(_roomIdText), reportMissing);
            Required(_startMatchText, nameof(_startMatchText), reportMissing);
        }

        private RoomPageServices Context => RequireContext<RoomPageServices>();

        private const string KeyOnline = "UI.Room.PlayerState.Online";
        private const string KeyConnecting = "UI.Room.PlayerState.Connecting";

        private bool _starting;
        private bool _leaving;

        protected override void OnShow(IUIData data)
        {
            if (Services == null) return;
            _starting = false;
            _leaving = false;
            _startMatchButton.interactable = true;
            string roomId = (data as RoomPageData)?.RoomId;
            bool hasRoom = !string.IsNullOrEmpty(roomId);
            _roomIdText.gameObject.SetActive(hasRoom);
            if (hasRoom) SetTextKey(_roomIdText, "UI.Room.Info", roomId);
            SetTextKey(_leaveText, "Common.Leave");
            OnButtonClick(_leaveButton, Leave);
            SetTextKey(_startMatchText, "UI.Room.StartMatch");
            IRoomWaitingSession waitingSession = Context.WaitingSession;
            OnButtonClick(_startMatchButton, () => StartMatchAsync(waitingSession).ForgetLogged("Page_Room.startMatch"));

            void OnWaitingChanged(RoomWaitingChangedEvent _) => RefreshWaitingRoom(waitingSession.Snapshot);
            waitingSession.Changed += OnWaitingChanged;
            TrackListener(() => waitingSession.Changed -= OnWaitingChanged);
            RefreshWaitingRoom(waitingSession.Snapshot);
        }

        protected override void OnLanguageChanged() => _playersList.Refresh();

        private void RefreshWaitingRoom(RoomWaitingSnapshot snapshot)
        {
            _startMatchButton.gameObject.SetActive(snapshot?.IsOwner == true);
            PageListSource.Show<RoomWaitingSeat, RoomSeatRow>(_playersList, snapshot?.Seats, (view, seat) =>
                view.Render(seat.Name, Translate(seat.Online ? KeyOnline : KeyConnecting)));
            int seated = snapshot?.Seats.Count ?? 0;
            int expected = snapshot?.ExpectedPlayers ?? 0;
            bool show = seated > 0 && expected > 0;
            _playerCountText.gameObject.SetActive(show);
            if (show) SetTextKey(_playerCountText, "UI.Room.Waiting", seated, expected);
        }

        private void Leave()
        {
            if (_leaving) return;
            _leaving = true;
            _startMatchButton.interactable = false;
            if (Context.BattleTerminator.LeaveMatch()) return;
            _leaving = false;
            _startMatchButton.interactable = !_starting;
        }

        private async UniTask StartMatchAsync(IRoomWaitingSession waitingSession)
        {
            if (_starting || _leaving || waitingSession.Snapshot?.IsOwner != true) return;
            int generation = Form.DisplayGeneration;
            CancellationToken displayToken = Form.DisplayToken;
            _starting = true;
            _startMatchButton.interactable = false;

            bool waitForPageClose = false;
            try
            {
                StartMatchResult result = await waitingSession.StartMatchAsync(displayToken);
                await UniTask.SwitchToMainThread();
                if (!Form.IsDisplayCurrent(generation) || displayToken.IsCancellationRequested || _leaving) return;

                waitForPageClose = result.Status == StartMatchStatus.Started;
                if (waitingSession.Snapshot == null) return;
                switch (result.Status)
                {
                    case StartMatchStatus.Rejected:
                        ShowToast(Translate("UI.Room.StartDenied", result.Reason));
                        break;
                    case StartMatchStatus.Busy:
                    case StartMatchStatus.Unconfirmed:
                        ShowToast(Translate("UI.Room.StartUnconfirmed"));
                        break;
                }
            }
            catch (OperationCanceledException) when (displayToken.IsCancellationRequested) { }
            finally
            {
                await UniTask.SwitchToMainThread();
                if (Form.IsDisplayCurrent(generation) && !displayToken.IsCancellationRequested && !_leaving)
                {
                    _starting = waitForPageClose;
                    _startMatchButton.interactable = !_starting;
                }
            }
        }

        protected override void OnPageHide()
        {
            PageListSource.Clear(_playersList);
        }
    }
}
