using System;
using LiteGame.Business.Lobby.Rooms.Logic.Contracts;
using LiteGame.HotFramework.UI.Mvp;
using LiteGame.HotFramework.UI.Widgets;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace LiteGame.Business.Lobby.Rooms.Presentation
{
    /// <summary>候战房间页纯 View：控件绑定、交互信号转发与席位渲染。</summary>
    public sealed class Page_RoomView : PageViewBase, IRoomPageView
    {
        private const string KeyOnline = "UI.Room.PlayerState.Online";
        private const string KeyConnecting = "UI.Room.PlayerState.Connecting";

        [SerializeField] private Button _leaveButton;
        [SerializeField] private Button _startMatchButton;
        [SerializeField] private SimpleListView _playersList;
        [SerializeField] private TMP_Text _leaveText;
        [SerializeField] private TMP_Text _playerCountText;
        [SerializeField] private TMP_Text _roomIdText;
        [SerializeField] private TMP_Text _startMatchText;

        public event Action LeaveClicked;
        public event Action StartMatchClicked;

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

        protected override void OnBindView()
        {
            Listen(_leaveButton.onClick, () => LeaveClicked?.Invoke());
            Listen(_startMatchButton.onClick, () => StartMatchClicked?.Invoke());
            BindListView(_playersList);
        }

        private string _lastRoomId;
        private bool _headerInitialized;

        protected override void OnUnbindView()
        {
            _headerInitialized = false;
            _lastRoomId = null;
        }

        protected override void OnLanguageRefreshed() => _playersList.Refresh();

        public void Render(in RoomViewState state)
        {
            if (!_headerInitialized || !string.Equals(_lastRoomId, state.RoomId, StringComparison.Ordinal))
            {
                _headerInitialized = true;
                _lastRoomId = state.RoomId;
                bool hasRoom = !string.IsNullOrEmpty(state.RoomId);
                _roomIdText.gameObject.SetActive(hasRoom);
                if (hasRoom) SetTextKey(_roomIdText, "UI.Room.Info", state.RoomId);
                SetTextKey(_leaveText, "Common.Leave");
                SetTextKey(_startMatchText, "UI.Room.StartMatch");
            }

            _startMatchButton.interactable = state.StartInteractable;
            RoomWaitingSnapshot snapshot = state.Snapshot;
            _startMatchButton.gameObject.SetActive(snapshot?.IsOwner == true);
            _playersList.Show<RoomWaitingSeat, RoomSeatRow>(snapshot?.Seats, (view, seat) =>
                view.Render(seat.Name, Translate(seat.Online ? KeyOnline : KeyConnecting)));
            int seated = snapshot?.Seats.Count ?? 0;
            int expected = snapshot?.ExpectedPlayers ?? 0;
            bool show = seated > 0 && expected > 0;
            _playerCountText.gameObject.SetActive(show);
            if (show) SetTextKey(_playerCountText, "UI.Room.Waiting", seated, expected);
        }

        public void ClearSeats() => _playersList.Clear();
    }
}
