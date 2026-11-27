using LiteGame.App.Contracts;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using LiteGame.HotFramework.UI.Widgets;
using LiteGame.Business.Lobby.Rooms.Logic.Contracts;
using LiteGame.Business.Account.Login.Logic.Contracts;
using LiteGame.HotFramework.UI.Pages;
using System;
using System.Collections.Generic;
using System.Globalization;
using Cysharp.Threading.Tasks;
using LiteGame.HotFramework.UI.Runtime;
using LiteGame.HotFramework.UI.Anim;
using LiteFramework.Core.Logging;
using LiteFramework.Adapters.Unity;
using LiteGame.HotFramework.UI.Navigation;
using LiteGame.App.Contracts.BattleLifecycle;

namespace LiteGame.Business.Lobby.Rooms.Presentation
{
    /// <summary>大厅页：房间列表轮询、快速进入/选房/建房、战绩与设置入口、看板娘互动。</summary>
    public sealed class Page_LobbyLogic : PageLogicBase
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

        private LobbyPageServices Context => RequireContext<LobbyPageServices>();
        private ILobbySession Meta => Context.Meta;

        private static readonly int[] PlayerCounts = { 2, 4, 6, 8 };
        private const float RefreshIntervalSeconds = 1f;
        private const float BubbleSeconds = 3f;
        private static readonly string[] BubbleKeys = { "UI.Lobby.Bubble1", "UI.Lobby.Bubble2", "UI.Lobby.Bubble3" };
        private static readonly int IdleState = Animator.StringToHash("Base Layer.Idle");
        private static readonly int GreetState = Animator.StringToHash("Base Layer.Greet");
        private static readonly int GreetTrigger = Animator.StringToHash("Greet");

        private bool _closed = true;
        private bool _entering;
        private bool _refreshPending;
        private float _refreshAccum;
        private string _statusKey;
        private bool _roomsOpen;
        private bool _createOpen;
        private float _bubble;
        private int _line;
        private IReadOnlyList<LobbyMapOption> _maps;
        private bool _hasCharacterAnimation;
        private bool _greetQueued;
        private bool _warnedCharacterAnimation;
        private string _matchmakingTicketId;
        private bool _matchPollPending;
        private float _matchPollAccum;

        protected override void OnShow(IUIData data)
        {
            var services = Form?.PageContext as LobbyPageServices;
            if (services == null) return;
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
            SetText(_playerNameText, services.Meta.AccountId);

            _hasCharacterAnimation = HasCharacterAnimation();
            if (!_hasCharacterAnimation && !_warnedCharacterAnimation)
            {
                _warnedCharacterAnimation = true;
                Log.Warning("大厅看板娘缺少有效的待机或点头动画，保留气泡互动。", LogTag.Anim);
            }
            ResetCharacterInteraction();
            _roomsContainer.gameObject.SetActive(false);
            _createParamsContainer.gameObject.SetActive(false);

            OnButtonClick(_quickEnterButton, OnQuickMatchClicked);
            OnButtonClick(_roomsButton, () => ShowRooms(true));
            OnButtonClick(_roomsCloseButton, () => ShowRooms(false));
            OnButtonClick(_createRoomButton, () => ShowCreate(true));
            OnButtonClick(_cancelCreateButton, () => ShowCreate(false));
            OnButtonClick(_confirmCreateButton, CreateRoom);
            OnButtonClick(_recordsButton, () => Go(PageIds.Page_Records));
            OnButtonClick(_settingsButton, () => Go(PageIds.Page_Settings));
            if (_trainingRangeButton != null) OnButtonClick(_trainingRangeButton, () => TryStartTrainingRange());
            OnButtonClick(_characterButton, Tap);

            SetupCreateParams(services.Maps());
            _closed = false;
            _entering = false;
            _statusKey = null;
            _roomsOpen = false;
            _createOpen = false;
            PageListSource.Clear(_roomsList);
            _refreshAccum = 0;
            _matchmakingTicketId = null;
            _matchPollPending = false;
            _matchPollAccum = 0f;
            RefreshRooms();
        }

        protected override void OnUpdate(float deltaTime)
        {
            if (_bubble > 0f)
            {
                _bubble -= UIAnimationClock.Delta;
                if (_bubble <= 0f) _bubbleContainer.gameObject.SetActive(false);
            }
            if (_greetQueued && !CharacterIsIdle()) _greetQueued = false;
            if (_closed) return;
            if (!string.IsNullOrEmpty(_matchmakingTicketId))
            {
                _matchPollAccum += deltaTime;
                if (_matchPollAccum >= RefreshIntervalSeconds)
                {
                    _matchPollAccum = 0f;
                    PollMatchmaking();
                }
            }
            _refreshAccum += deltaTime;
            if (_refreshAccum < RefreshIntervalSeconds) return;
            _refreshAccum = 0f;
            RefreshRooms();
        }

        protected override void OnReveal()
        {
            if (_closed) return;
            ResetCharacterInteraction();
            _refreshAccum = 0f;
            RefreshRooms();
        }

        private void SetupCreateParams(IReadOnlyList<LobbyMapOption> maps)
        {
            _maps = maps;
            var mapOptions = new List<string>(_maps.Count);
            for (int i = 0; i < _maps.Count; i++) mapOptions.Add(_maps[i].Name);
            SetDropdownOptions(_mapDropdown, mapOptions);
            _mapDropdown.SetValueWithoutNotify(0);

            var countOptions = new List<string>(PlayerCounts.Length);
            for (int i = 0; i < PlayerCounts.Length; i++)
            {
                int count = PlayerCounts[i];
                countOptions.Add(Locale != null ? Locale.Format("UI.Lobby.PlayersOption", count)
                                                : count.ToString(CultureInfo.InvariantCulture));
            }
            SetDropdownOptions(_playersDropdown, countOptions);
            _playersDropdown.SetValueWithoutNotify(0);
        }

        private int SelectedMapId()
        {
            int index = _mapDropdown.value;
            return _maps != null && index >= 0 && index < _maps.Count ? _maps[index].Id : 0;
        }

        private int SelectedPlayers()
        {
            int index = _playersDropdown.value;
            return index >= 0 && index < PlayerCounts.Length ? PlayerCounts[index] : 0;
        }

        private void SetStatus(string key)
        {
            if (string.Equals(_statusKey, key, StringComparison.Ordinal)) return;
            _statusKey = key;
            SetTextKey(_roomListStatusText, key);
        }

        private void RefreshRooms()
        {
            if (_closed || _entering || _refreshPending) return;
            ILobbySession meta = Meta;
            if (!meta.IsConfigured)
            {
                SetStatus("UI.Login.NoServer");
                return;
            }
            _refreshPending = true;
            RefreshRoomsAsync(meta).ForgetLogged("Page_Lobby.refresh");
        }

        private async UniTask RefreshRoomsAsync(ILobbySession meta)
        {
            int generation = Form.DisplayGeneration;
            MetaResult<IReadOnlyList<MetaRoomRow>> result;
            try { result = await meta.ListRoomsAsync(Form.DisplayToken); }
            catch (OperationCanceledException) { _refreshPending = false; return; }
            catch (Exception ex)
            {
                Log.Error("房间列表查询失败:" + ex.Message, GameLogTags.Meta);
                result = MetaResult<IReadOnlyList<MetaRoomRow>>.Fail("Internal");
            }
            _refreshPending = false;
            if (_closed || _entering || !Form.IsDisplayCurrent(generation)) return;
            if (!result.Ok)
            {
                SetStatus("UI.Lobby.ListFailed");
                return;
            }
            int count = result.Value != null ? result.Value.Count : 0;
            SetStatus(count == 0 ? "UI.Lobby.RoomEmpty" : "UI.Lobby.Ready");
            PushRooms(result.Value);
        }

        private void PushRooms(IReadOnlyList<MetaRoomRow> rooms)
        {
            PageListSource.Show<MetaRoomRow, RoomListRow>(_roomsList, rooms, (view, room) =>
            {
                string name = string.IsNullOrEmpty(room.MapName) ? room.RoomId : room.RoomId + " · " + room.MapName;
                view.Render(room.RoomId, name, Translate("UI.Lobby.RoomState", room.Players, room.ExpectedPlayers), Enter);
            });
        }

        protected override void OnLanguageChanged() => _roomsList.Refresh();

        private void Enter(string roomId)
        {
            if (_entering) return;
            ILobbySession meta = Meta;
            if (!meta.IsConfigured)
            {
                SetStatus("UI.Login.NoServer");
                return;
            }
            _entering = true;
            _quickEnterButton.interactable = false;
            SetStatus("UI.Lobby.Allocating");
            EnterAsync(meta, roomId ?? string.Empty).ForgetLogged("Page_Lobby.enter");
        }

        private async UniTask EnterAsync(ILobbySession meta, string roomId)
        {
            int generation = Form.DisplayGeneration;
            MetaResult<string> result;
            try
            {
                result = string.IsNullOrEmpty(roomId)
                    ? await meta.QuickEnterAsync(Form.DisplayToken)
                    : await meta.EnterRoomAsync(roomId, Form.DisplayToken);
            }
            catch (OperationCanceledException)
            {
                if (Form.IsDisplayCurrent(generation)) _entering = false;
                return;
            }
            catch (Exception ex)
            {
                Log.Error("进房失败:" + ex.Message, GameLogTags.Meta);
                result = MetaResult<string>.Fail("Internal");
            }
            if (!Form.IsDisplayCurrent(generation)) return;
            _entering = false;
            _quickEnterButton.interactable = true;
            if (result.Ok)
            {
                Replace(PageIds.Page_Room, new RoomPageData(result.Value));
                return;
            }
            SetStatus("UI.Lobby.EnterFailed");
            ShowToast(Locale != null ? Locale.Get("UI.Lobby.EnterFailed") : "UI.Lobby.EnterFailed");
        }

        private void CreateRoom()
        {
            if (_entering) return;
            ILobbySession meta = Meta;
            if (!meta.IsConfigured)
            {
                SetStatus("UI.Login.NoServer");
                return;
            }
            _entering = true;
            _confirmCreateButton.interactable = false;
            SetStatus("UI.Lobby.Creating");
            CreateRoomAsync(meta, SelectedMapId(), SelectedPlayers()).ForgetLogged("Page_Lobby.create");
        }

        private async UniTask CreateRoomAsync(ILobbySession meta, int mapId, int expectedPlayers)
        {
            int generation = Form.DisplayGeneration;
            MetaResult<string> result;
            try { result = await meta.CreateRoomAsync(mapId, expectedPlayers, Form.DisplayToken); }
            catch (OperationCanceledException)
            {
                if (Form.IsDisplayCurrent(generation)) _entering = false;
                return;
            }
            catch (Exception ex)
            {
                Log.Error("建房失败:" + ex.Message, GameLogTags.Meta);
                result = MetaResult<string>.Fail("Internal");
            }
            if (!Form.IsDisplayCurrent(generation)) return;
            _entering = false;
            _confirmCreateButton.interactable = true;
            if (result.Ok)
            {
                Replace(PageIds.Page_Room, new RoomPageData(result.Value));
                return;
            }
            SetStatus("UI.Lobby.CreateFailed");
            ShowToast(Locale != null ? Locale.Get("UI.Lobby.CreateFailed") : "UI.Lobby.CreateFailed");
        }

        private void ShowRooms(bool open)
        {
            _roomsOpen = open;
            _roomsContainer.gameObject.SetActive(open);
            if (!open) return;
            _createOpen = false;
            _createParamsContainer.gameObject.SetActive(false);
            _refreshAccum = 0f;
            RefreshRooms();
        }

        private void ShowCreate(bool open)
        {
            _createOpen = open;
            _createParamsContainer.gameObject.SetActive(open);
            if (!open) return;
            _roomsOpen = false;
            _roomsContainer.gameObject.SetActive(false);
        }

        private bool HasCharacterAnimation()
        {
            if (_characterAnimator == null || _characterAnimator.runtimeAnimatorController == null ||
                _characterAnimator.avatar == null || !_characterAnimator.avatar.isValid ||
                !_characterAnimator.avatar.isHuman || !_characterAnimator.HasState(0, IdleState) ||
                !_characterAnimator.HasState(0, GreetState)) return false;
            foreach (var parameter in _characterAnimator.parameters)
                if (parameter.nameHash == GreetTrigger && parameter.type == AnimatorControllerParameterType.Trigger)
                    return true;
            return false;
        }

        private void Tap()
        {
            if (Form.State != UIFormState.Active || _closed || _entering || _roomsOpen || _createOpen || _greetQueued) return;
            if (_hasCharacterAnimation && _characterAnimator.isActiveAndEnabled)
            {
                if (!CharacterIsIdle()) return;
                _greetQueued = true;
                _characterAnimator.SetTrigger(GreetTrigger);
            }

            _bubble = BubbleSeconds;
            SetTextKey(_bubbleText, BubbleKeys[_line]);
            _line = (_line + 1) % BubbleKeys.Length;
            _bubbleContainer.gameObject.SetActive(true);
        }

        private bool CharacterIsIdle() => !_characterAnimator.isActiveAndEnabled ||
            (!_characterAnimator.IsInTransition(0) &&
             _characterAnimator.GetCurrentAnimatorStateInfo(0).fullPathHash == IdleState);

        private void ResetCharacterInteraction()
        {
            _line = 0;
            _bubble = 0f;
            _greetQueued = false;
            _bubbleContainer.gameObject.SetActive(false);
            if (!_hasCharacterAnimation || !_characterAnimator.isActiveAndEnabled) return;
            _characterAnimator.ResetTrigger(GreetTrigger);
            _characterAnimator.Play(IdleState, 0, 0f);
        }

        protected override void OnPageHide()
        {
            _entering = false;
            _closed = true;
            _matchmakingTicketId = null;
            _matchPollPending = false;
            ResetCharacterInteraction();
            PageListSource.Clear(_roomsList);
        }

        public bool TryStartTrainingRange() => Context.TryStartTraining?.Invoke() == true;

        private void OnQuickMatchClicked()
        {
            if (_entering) return;
            IMatchmakingSession mm = Context.Matchmaking;
            if (mm == null)
            {
                Enter(string.Empty);
                return;
            }
            if (!Meta.IsConfigured)
            {
                SetStatus("UI.Login.NoServer");
                return;
            }
            if (!string.IsNullOrEmpty(_matchmakingTicketId))
            {
                CancelMatchmakingAsync(mm, _matchmakingTicketId).ForgetLogged("Page_Lobby.matchCancel");
                return;
            }
            EnqueueQuickMatchAsync(mm).ForgetLogged("Page_Lobby.quickMatch");
        }

        private async UniTask EnqueueQuickMatchAsync(IMatchmakingSession mm)
        {
            int generation = Form.DisplayGeneration;
            _quickEnterButton.interactable = false;
            var call = await mm.EnqueueAsync(modeId: 1, partyId: null, Form.DisplayToken);
            if (_closed || !Form.IsDisplayCurrent(generation)) return;
            _quickEnterButton.interactable = true;
            if (!call.Ok)
            {
                ShowToast(MetaFailure.GetReason(call.Failure));
                return;
            }
            HandleMatchmakingStatus(call.Value);
        }

        private async UniTask CancelMatchmakingAsync(IMatchmakingSession mm, string ticketId)
        {
            int generation = Form.DisplayGeneration;
            _quickEnterButton.interactable = false;
            await mm.CancelAsync(ticketId, Form.DisplayToken);
            if (_closed || !Form.IsDisplayCurrent(generation)) return;
            _matchmakingTicketId = null;
            _quickEnterButton.interactable = true;
            SetTextKey(_quickEnterText, "UI.Lobby.QuickEnter");
        }

        private void PollMatchmaking()
        {
            if (_closed || _entering || _matchPollPending || string.IsNullOrEmpty(_matchmakingTicketId)) return;
            IMatchmakingSession mm = Context.Matchmaking;
            if (mm == null) return;
            _matchPollPending = true;
            PollMatchmakingAsync(mm).ForgetLogged("Page_Lobby.matchPoll");
        }

        private async UniTask PollMatchmakingAsync(IMatchmakingSession mm)
        {
            int generation = Form.DisplayGeneration;
            try
            {
                var call = await mm.PollStatusAsync(Form.DisplayToken);
                if (_closed || !Form.IsDisplayCurrent(generation)) return;
                if (call.Ok)
                    HandleMatchmakingStatus(call.Value);
            }
            finally { _matchPollPending = false; }
        }

        private void HandleMatchmakingStatus(MatchStatusView status)
        {
            if (string.Equals(status.Status, "matched", StringComparison.Ordinal) && !string.IsNullOrEmpty(status.RoomId))
            {
                _matchmakingTicketId = null;
                SetTextKey(_quickEnterText, "UI.Lobby.QuickEnter");
                Enter(status.RoomId);
                return;
            }
            if (string.Equals(status.Status, "queued", StringComparison.Ordinal))
            {
                _matchmakingTicketId = status.TicketId;
                _matchPollAccum = 0f;
                SetText(_quickEnterText, "取消匹配 (排队中...)");
                return;
            }
            _matchmakingTicketId = null;
            SetTextKey(_quickEnterText, "UI.Lobby.QuickEnter");
        }
    }

    public sealed class LobbyPageServices : PageServices
    {
        public LobbyPageServices(UINavigationController nav, UIService ui, ILobbySession meta,
            Func<IReadOnlyList<LobbyMapOption>> maps, IMatchmakingSession matchmaking = null,
            Func<bool> tryStartTraining = null) : base(nav, ui)
        {
            Meta = meta ?? throw new ArgumentNullException(nameof(meta));
            Maps = maps ?? throw new ArgumentNullException(nameof(maps));
            Matchmaking = matchmaking;
            TryStartTraining = tryStartTraining;
        }
        public ILobbySession Meta { get; }
        public Func<IReadOnlyList<LobbyMapOption>> Maps { get; }
        public IMatchmakingSession Matchmaking { get; }
        public Func<bool> TryStartTraining { get; }

        public static void RegisterPages(Action<int, PageServices> bind, UINavigationController nav,
            UIService ui, ILobbySession lobby, Func<IReadOnlyList<LobbyMapOption>> maps, IBattleTerminator battleTerminator,
            IRoomWaitingSession waitingSession, IMatchmakingSession matchmaking = null,
            Func<bool> tryStartTraining = null)
        {
            if (bind == null) throw new ArgumentNullException(nameof(bind));
            bind(PageIds.Page_Lobby, new LobbyPageServices(nav, ui, lobby, maps, matchmaking, tryStartTraining));
            bind(PageIds.Page_Room, new RoomPageServices(nav, ui, battleTerminator, waitingSession));
        }
    }
}
