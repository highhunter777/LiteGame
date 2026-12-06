using System;
using System.Collections.Generic;
using System.Threading;
using LiteGame.App.Contracts;
using LiteGame.App.Contracts.Loadout;
using LiteGame.Business.Lobby.Loadout.Presentation;
using LiteGame.Business.Lobby.Rooms.Logic.Contracts;
using LiteGame.HotFramework.UI.Mvp;
using LiteGame.HotFramework.UI.Widgets;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace LiteGame.Business.Lobby.Rooms.Presentation
{
    /// <summary>大厅页纯 View：控件绑定、交互信号转发、列表与 3D 角色舞台表现组件挂载。</summary>
    public sealed class Page_LobbyView : PageViewBase, ILobbyPageView
    {
        [SerializeField] private Animator _characterAnimator;
        [SerializeField] private Button _cancelCreateButton;
        [SerializeField] private Button _characterButton;
        [SerializeField] private Button _confirmCreateButton;
        [SerializeField] private Button _createRoomButton;
        [SerializeField] private Button _quickEnterButton;
        [SerializeField] private Button _recordsButton;
        [SerializeField] private Button _roomsButton;
        [SerializeField] private Button _roomsCloseButton;
        [SerializeField] private Button _settingsButton;
        [SerializeField] private Button _trainingRangeButton;
        [SerializeField] private Button _loadoutTabButton;
        [SerializeField] private Button _loadoutPreviewButton;
        [SerializeField] private TMP_Text _loadoutPreviewTitleText;
        [SerializeField] private TMP_Text _loadoutPreviewSummaryText;
        [SerializeField] private RectTransform _bubbleContainer;
        [SerializeField] private RectTransform _createParamsContainer;
        [SerializeField] private RectTransform _roomsContainer;
        [SerializeField] private Dropdown _mapDropdown;
        [SerializeField] private Dropdown _playersDropdown;
        [SerializeField] private TMP_Text _bubbleText;
        [SerializeField] private TMP_Text _cancelCreateText;
        [SerializeField] private TMP_Text _confirmCreateText;
        [SerializeField] private TMP_Text _createRoomText;
        [SerializeField] private TMP_Text _createTitleText;
        [SerializeField] private TMP_Text _mapLabelText;
        [SerializeField] private TMP_Text _playerNameText;
        [SerializeField] private TMP_Text _playersLabelText;
        [SerializeField] private TMP_Text _quickEnterText;
        [SerializeField] private TMP_Text _recordsText;
        [SerializeField] private TMP_Text _roomListStatusText;
        [SerializeField] private TMP_Text _roomsText;
        [SerializeField] private TMP_Text _roomsCloseText;
        [SerializeField] private TMP_Text _roomsTitleText;
        [SerializeField] private TMP_Text _settingsText;
        [SerializeField] private SimpleListView _roomsList;
        [SerializeField] private RectTransform _mapPreviewContainer;
        [SerializeField] private Image _mapPreviewImage;
        [SerializeField] private MapCardSpriteEntry[] _mapCardSprites;

        [Serializable]
        private struct MapCardSpriteEntry
        {
            public int MapId;
            public Sprite Sprite;
        }

        private LobbyCharacterStageComponent _characterStage;

        public event Action<int> TopNavRequested;
        public event Action BackRequested { add { } remove { } }
        public event Action QuickMatchClicked;
        public event Action<bool> RoomsToggled;
        public event Action<bool> CreateToggled;
        public event Action<int, int> ConfirmCreateClicked;
        public event Action<string> EnterRoomClicked;
        public event Action<int> MapSelectionChanged;
        public event Action TrainingRangeClicked;
        public event Action CharacterTapped;

        public override void ValidateBindings(Action<string> reportMissing)
        {
            Required(_cancelCreateButton, nameof(_cancelCreateButton), reportMissing);
            Required(_characterButton, nameof(_characterButton), reportMissing);
            Required(_confirmCreateButton, nameof(_confirmCreateButton), reportMissing);
            Required(_createRoomButton, nameof(_createRoomButton), reportMissing);
            Required(_quickEnterButton, nameof(_quickEnterButton), reportMissing);
            Required(_recordsButton, nameof(_recordsButton), reportMissing);
            Required(_roomsButton, nameof(_roomsButton), reportMissing);
            Required(_roomsCloseButton, nameof(_roomsCloseButton), reportMissing);
            Required(_settingsButton, nameof(_settingsButton), reportMissing);
            Required(_bubbleContainer, nameof(_bubbleContainer), reportMissing);
            Required(_createParamsContainer, nameof(_createParamsContainer), reportMissing);
            Required(_roomsContainer, nameof(_roomsContainer), reportMissing);
            Required(_mapDropdown, nameof(_mapDropdown), reportMissing);
            Required(_playersDropdown, nameof(_playersDropdown), reportMissing);
            Required(_bubbleText, nameof(_bubbleText), reportMissing);
            Required(_cancelCreateText, nameof(_cancelCreateText), reportMissing);
            Required(_confirmCreateText, nameof(_confirmCreateText), reportMissing);
            Required(_createRoomText, nameof(_createRoomText), reportMissing);
            Required(_createTitleText, nameof(_createTitleText), reportMissing);
            Required(_mapLabelText, nameof(_mapLabelText), reportMissing);
            Required(_playerNameText, nameof(_playerNameText), reportMissing);
            Required(_playersLabelText, nameof(_playersLabelText), reportMissing);
            Required(_quickEnterText, nameof(_quickEnterText), reportMissing);
            Required(_recordsText, nameof(_recordsText), reportMissing);
            Required(_roomListStatusText, nameof(_roomListStatusText), reportMissing);
            Required(_roomsText, nameof(_roomsText), reportMissing);
            Required(_roomsCloseText, nameof(_roomsCloseText), reportMissing);
            Required(_roomsTitleText, nameof(_roomsTitleText), reportMissing);
            Required(_settingsText, nameof(_settingsText), reportMissing);
            RequiredList<RoomListRow>(_roomsList, nameof(_roomsList), reportMissing);
        }

        protected override void OnBindView()
        {
            _characterStage?.Dispose();
            _characterStage = new LobbyCharacterStageComponent(
                _characterAnimator,
                _bubbleContainer,
                _bubbleText,
                (label, key) => SetTextKey(label, key));

            BindListView(_roomsList);
            Listen(_quickEnterButton.onClick, () => QuickMatchClicked?.Invoke());
            Listen(_roomsButton.onClick, () => RoomsToggled?.Invoke(true));
            Listen(_roomsCloseButton.onClick, () => RoomsToggled?.Invoke(false));
            Listen(_createRoomButton.onClick, () => CreateToggled?.Invoke(true));
            Listen(_cancelCreateButton.onClick, () => CreateToggled?.Invoke(false));
            Listen(_confirmCreateButton.onClick, () => ConfirmCreateClicked?.Invoke(_mapDropdown.value, _playersDropdown.value));
            Listen(_recordsButton.onClick, () => TopNavRequested?.Invoke(PageIds.Page_Records));
            Listen(_settingsButton.onClick, () => TopNavRequested?.Invoke(PageIds.Page_Settings));
            if (_trainingRangeButton != null) Listen(_trainingRangeButton.onClick, () => TrainingRangeClicked?.Invoke());
            if (_loadoutTabButton != null) Listen(_loadoutTabButton.onClick, () => TopNavRequested?.Invoke(PageIds.Page_Loadout));
            if (_loadoutPreviewButton != null) Listen(_loadoutPreviewButton.onClick, () => TopNavRequested?.Invoke(PageIds.Page_Loadout));
            Listen(_characterButton.onClick, () => CharacterTapped?.Invoke());
            Listen(_mapDropdown.onValueChanged, idx => MapSelectionChanged?.Invoke(idx));
        }

        protected override void OnUnbindView()
        {
            _characterStage?.Dispose();
            _characterStage = null;
        }

        protected override void OnLanguageRefreshed() => _roomsList.Refresh();

        public void SetStaticLabels(string accountId)
        {
            SetTextKey(_quickEnterText, "UI.Lobby.QuickEnter");
            SetTextKey(_roomsText, "UI.Lobby.RoomList");
            SetTextKey(_createRoomText, "UI.Lobby.CreateRoom");
            SetTextKey(_recordsText, "UI.Lobby.Records");
            SetTextKey(_settingsText, "Common.Settings");
            SetTextKey(_roomsTitleText, "UI.Lobby.RoomList");
            SetTextKey(_roomsCloseText, "Common.Close");
            SetTextKey(_createTitleText, "UI.Lobby.CreateRoom");
            SetTextKey(_mapLabelText, "UI.Lobby.Map");
            SetTextKey(_playersLabelText, "UI.Lobby.Players");
            SetTextKey(_confirmCreateText, "UI.Lobby.Create");
            SetTextKey(_cancelCreateText, "Common.Cancel");
            SetText(_playerNameText, accountId);
        }

        public void SetCreateOptions(IReadOnlyList<string> mapNames, IReadOnlyList<string> playerCountLabels)
        {
            SetDropdownOptions(_mapDropdown, mapNames);
            _mapDropdown.SetValueWithoutNotify(0);
            SetDropdownOptions(_playersDropdown, playerCountLabels);
            _playersDropdown.SetValueWithoutNotify(0);
        }

        public void RenderMapPreview(int mapId)
        {
            if (_mapPreviewImage == null) return;
            Sprite sprite = ResolveMapCardSprite(mapId);
            if (sprite != null) _mapPreviewImage.sprite = sprite;
            GameObject target = _mapPreviewContainer != null ? _mapPreviewContainer.gameObject : _mapPreviewImage.gameObject;
            target.SetActive(sprite != null);
        }

        public void RenderState(in LobbyViewState state)
        {
            _roomsContainer.gameObject.SetActive(state.RoomsOpen);
            _createParamsContainer.gameObject.SetActive(state.CreateOpen);
            if (!string.IsNullOrEmpty(state.RoomListStatusKey))
                SetTextKey(_roomListStatusText, state.RoomListStatusKey);
            _quickEnterButton.interactable = state.QuickEnterInteractable;
            if (!string.IsNullOrEmpty(state.QuickEnterCustomLabel))
                SetText(_quickEnterText, state.QuickEnterCustomLabel);
            else if (!string.IsNullOrEmpty(state.QuickEnterLabelKey))
                SetTextKey(_quickEnterText, state.QuickEnterLabelKey);
            _confirmCreateButton.interactable = state.ConfirmCreateInteractable;
            if (_loadoutPreviewTitleText != null && state.LoadoutTitle != null)
                SetText(_loadoutPreviewTitleText, state.LoadoutTitle);
            if (_loadoutPreviewSummaryText != null && state.LoadoutSummary != null)
                SetText(_loadoutPreviewSummaryText, state.LoadoutSummary);
        }

        public void RenderRooms(IReadOnlyList<MetaRoomRow> rooms)
        {
            _roomsList.Show<MetaRoomRow, RoomListRow>(rooms, (view, room) =>
            {
                string name = string.IsNullOrEmpty(room.MapName) ? room.RoomId : room.RoomId + " · " + room.MapName;
                view.Render(room.RoomId, name, Translate("UI.Lobby.RoomState", room.Players, room.ExpectedPlayers),
                    roomId => EnterRoomClicked?.Invoke(roomId));
            });
        }

        public void ClearRooms() => _roomsList.Clear();

        public void TickStagePresentation() => _characterStage?.Tick();

        public void ShowStageWeapon(int weaponDefId, IWeaponCatalogService catalog, CancellationToken displayToken)
            => _characterStage?.ShowWeapon(weaponDefId, catalog, displayToken);

        public void GreetStageCharacter() => _characterStage?.Greet();

        public void ResetStageCharacter() => _characterStage?.Reset();

        private Sprite ResolveMapCardSprite(int mapId)
        {
            if (_mapCardSprites == null) return null;
            for (int i = 0; i < _mapCardSprites.Length; i++)
                if (_mapCardSprites[i].MapId == mapId) return _mapCardSprites[i].Sprite;
            return null;
        }
    }
}
