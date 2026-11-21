using UnityEngine;
using UnityEngine.UI;
using LiteFramework.Services.UI.Widgets.List;
using System;
using LiteGame.App.Pages;
using LiteGame.Battle.Session.Room;
using System.Collections.Generic;
using LiteFramework.Services.UI.Form;

namespace LiteGame.Lobby.Presentation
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
        private IRoomView Room => Context.Room;

        private const string KeyOnline = "UI.Room.PlayerState.Online";
        private const string KeyConnecting = "UI.Room.PlayerState.Connecting";

        private bool _starting;

        protected override void OnShow(IUIData data)
        {
            if (Services == null) return;
            _starting = false;
            _startMatchButton.interactable = true;           // 复用页复位：上次点开局后的禁钮不得残留
            string roomId = (data as RoomPageData)?.RoomId;
            bool hasRoom = !string.IsNullOrEmpty(roomId);
            _roomIdText.gameObject.SetActive(hasRoom);
            if (hasRoom) SetTextKey(_roomIdText, "UI.Room.Info", roomId);
            _playerCountText.gameObject.SetActive(false);              // 席位面到达再显（不显假数）

            SetTextKey(_leaveText, "Common.Leave");
            OnButtonClick(_leaveButton, Leave);
            _startMatchButton.gameObject.SetActive(false);               // 缺省隐藏（非房主/未进房不显）
            SetTextKey(_startMatchText, "UI.Room.StartMatch");
            OnButtonClick(_startMatchButton, StartMatch);

            IRoomView room = Room;
            room.OwnerChanged += OnOwner;
            room.SeatsChanged += OnSeats;
            room.StartMatchDenied += OnStartDenied;
            TrackListener(() => room.OwnerChanged -= OnOwner);
            TrackListener(() => room.SeatsChanged -= OnSeats);
            TrackListener(() => room.StartMatchDenied -= OnStartDenied);
            OnOwner(room.IsOwner);                              // 订阅即回放
            OnSeats(room.Seats);
        }

        private void OnOwner(bool isOwner) => _startMatchButton.gameObject.SetActive(isOwner);

        private void OnSeats(IReadOnlyList<RoomSeat> seats)
        {
            PageListSource.Show<RoomSeat, RoomSeatRow>(_playersList, seats, (view, seat) =>
                view.Render(seat.Name, Translate(seat.Online ? KeyOnline : KeyConnecting)));
            RefreshWaiting(seats.Count);
        }

        protected override void OnLanguageChanged() => _playersList.Refresh();

        /// <summary>等待人数：分子 = 在册席位、分母 = JoinAck 房规模；任一未就绪一律隐藏。</summary>
        private void RefreshWaiting(int seated)
        {
            int expected = Room.ExpectedPlayers;
            bool show = seated > 0 && expected > 0;
            _playerCountText.gameObject.SetActive(show);
            if (show) SetTextKey(_playerCountText, "UI.Room.Waiting", seated, expected);
        }

        /// <summary>离房：只表达离房意图，页面保留到统一恢复清理完成后由 PageFlow 回大厅。</summary>
        private void Leave() => Context.BattleTerminator.LeaveMatch();

        private void StartMatch()
        {
            if (_starting) return;
            _starting = true;
            _startMatchButton.interactable = false;
            Room.RequestStartMatch();                           // 成功不回调（OnStartGame 流程接管关页）
        }

        private void OnStartDenied(string reason)
        {
            _starting = false;
            _startMatchButton.interactable = true;
            string text = Locale != null ? Locale.Format("UI.Room.StartDenied", reason) : "UI.Room.StartDenied";
            ShowToast(text);
        }

        protected override void OnPageHide()
        {
            _starting = false;
            PageListSource.Clear(_playersList);
        }
    }
}
