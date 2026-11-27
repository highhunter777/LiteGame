using TMPro;
using UnityEngine;
using UnityEngine.UI;
using LiteGame.HotFramework.UI.Widgets;
using System;
using System.Threading;
using Cysharp.Threading.Tasks;
using LiteFramework.Adapters.Unity;
using LiteGame.HotFramework.UI.Pages;
using LiteGame.App.Contracts.BattleLifecycle;
using LiteGame.HotFramework.UI.Runtime;

namespace LiteGame.Business.Lobby.Rooms.Presentation
{
    /// <summary>房间页 View：绑定控件与渲染，状态与操作委托给 <see cref="RoomPresenter"/>。</summary>
    public sealed class Page_RoomLogic : PageLogicBase, IRoomPageView
    {
        [SerializeField] private Button _leaveButton;
        [SerializeField] private Button _startMatchButton;
        [SerializeField] private SimpleListView _playersList;
        [SerializeField] private TMP_Text _leaveText;
        [SerializeField] private TMP_Text _playerCountText;
        [SerializeField] private TMP_Text _roomIdText;
        [SerializeField] private TMP_Text _startMatchText;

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

        private RoomPresenter _presenter;

        protected override void OnShow(IUIData data)
        {
            if (Services == null) return;
            string roomId = (data as RoomPageData)?.RoomId;
            bool hasRoom = !string.IsNullOrEmpty(roomId);
            _roomIdText.gameObject.SetActive(hasRoom);
            if (hasRoom) SetTextKey(_roomIdText, "UI.Room.Info", roomId);
            SetTextKey(_leaveText, "Common.Leave");
            SetTextKey(_startMatchText, "UI.Room.StartMatch");

            _presenter?.Dispose();
            _presenter = new RoomPresenter(this, Context.WaitingSession, Context.BattleTerminator, Form.IsDisplayCurrent, Events);
            TrackListener(() =>
            {
                _presenter?.Dispose();
                _presenter = null;
            });

            OnButtonClick(_leaveButton, () => _presenter?.RequestLeave());
            OnButtonClick(_startMatchButton, () =>
            {
                if (_presenter != null)
                    _presenter.RequestStartMatchAsync(Form.DisplayGeneration, Form.DisplayToken).ForgetLogged("Page_Room.startMatch");
            });
        }

        protected override void OnLanguageChanged() => _playersList.Refresh();

        void IRoomPageView.SetStartInteractable(bool interactable) => _startMatchButton.interactable = interactable;

        void IRoomPageView.RenderWaitingRoom(RoomWaitingSnapshot snapshot)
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

        void IRoomPageView.ShowStartDenied(string reason) => ShowToast(Translate("UI.Room.StartDenied", reason));

        void IRoomPageView.ShowStartUnconfirmed() => ShowToast(Translate("UI.Room.StartUnconfirmed"));

        protected override void OnPageHide()
        {
            _presenter?.Dispose();
            _presenter = null;
            PageListSource.Clear(_playersList);
        }
    }
}
