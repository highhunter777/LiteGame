using System;
using System.Collections.Generic;
using System.Globalization;
using Cysharp.Threading.Tasks;
using LiteFramework.Adapters.Unity;
using LiteFramework.Core.Logging;
using LiteGame.App.Contracts;
using LiteGame.App.Contracts.BattleLifecycle;
using LiteGame.App.Contracts.Loadout;
using LiteGame.Business.Account.Login.Logic.Contracts;
using LiteGame.Business.Lobby.Loadout.Logic.Contracts;
using LiteGame.Business.Lobby.Loadout.Presentation;
using LiteGame.Business.Lobby.Rooms.Logic.Contracts;
using LiteGame.HotFramework.UI.Mvp;
using LiteGame.HotFramework.UI.Runtime;
using LiteSim.Weapon;

namespace LiteGame.Business.Lobby.Rooms.Presentation
{
    /// <summary>大厅页只读视图状态快照（单次推送，View 内部按字段变化增量写入）。</summary>
    public readonly struct LobbyViewState
    {
        public readonly bool RoomsOpen;
        public readonly bool CreateOpen;
        public readonly string RoomListStatusKey;
        public readonly bool QuickEnterInteractable;
        public readonly string QuickEnterLabelKey;
        public readonly string QuickEnterCustomLabel;
        public readonly bool ConfirmCreateInteractable;
        public readonly string LoadoutTitle;
        public readonly string LoadoutSummary;

        public LobbyViewState(bool roomsOpen, bool createOpen, string roomListStatusKey,
            bool quickEnterInteractable, string quickEnterLabelKey, string quickEnterCustomLabel,
            bool confirmCreateInteractable, string loadoutTitle, string loadoutSummary)
        {
            RoomsOpen = roomsOpen;
            CreateOpen = createOpen;
            RoomListStatusKey = roomListStatusKey;
            QuickEnterInteractable = quickEnterInteractable;
            QuickEnterLabelKey = quickEnterLabelKey;
            QuickEnterCustomLabel = quickEnterCustomLabel;
            ConfirmCreateInteractable = confirmCreateInteractable;
            LoadoutTitle = loadoutTitle;
            LoadoutSummary = loadoutSummary;
        }
    }

    public interface ILobbyPageView : IUIPageView, ILobbyTopBarView
    {
        event Action QuickMatchClicked;
        event Action<bool> RoomsToggled;
        event Action<bool> CreateToggled;
        event Action<int, int> ConfirmCreateClicked;
        event Action<string> EnterRoomClicked;
        event Action<int> MapSelectionChanged;
        event Action TrainingRangeClicked;
        event Action CharacterTapped;

        void SetStaticLabels(string accountId);
        void SetCreateOptions(IReadOnlyList<string> mapNames, IReadOnlyList<string> playerCountLabels);
        void RenderMapPreview(int mapId);
        void RenderState(in LobbyViewState state);
        void RenderRooms(IReadOnlyList<MetaRoomRow> rooms);
        void ClearRooms();
        void TickStagePresentation();
        void ShowStageWeapon(int weaponDefId, IWeaponCatalogService catalog, System.Threading.CancellationToken displayToken);
        void GreetStageCharacter();
        void ResetStageCharacter();
    }

    /// <summary>大厅页纯 C# Presenter：承接房间轮询、匹配队列、进房/建房、配枪预览同步与看板娘触发。</summary>
    public sealed class LobbyPresenter : PagePresenterBase<ILobbyPageView>
    {
        private static readonly int[] PlayerCounts = { 2, 4, 6, 8 };
        private const float RefreshIntervalSeconds = 1f;

        private readonly ILobbySession _meta;
        private readonly Func<IReadOnlyList<LobbyMapOption>> _mapsProvider;
        private readonly ILobbyAccountSession _matchmaking;
        private readonly Func<bool> _tryStartTraining;
        private readonly ILoadoutService _loadout;
        private readonly IWeaponCatalogService _weaponCatalog;

        private IReadOnlyList<LobbyMapOption> _maps;
        private int _selectedMapIndex;
        private bool _closed = true;
        private bool _entering;
        private bool _refreshPending;
        private float _refreshAccum;
        private string _statusKey;
        private bool _roomsOpen;
        private bool _createOpen;
        private bool _quickEnterInteractable = true;
        private string _quickEnterLabelKey = "UI.Lobby.QuickEnter";
        private string _quickEnterCustomLabel;
        private bool _confirmCreateInteractable = true;
        private string _loadoutTitle;
        private string _loadoutSummary;
        private string _matchmakingTicketId;
        private bool _matchPollPending;
        private float _matchPollAccum;

        public LobbyPresenter(
            ILobbySession meta,
            Func<IReadOnlyList<LobbyMapOption>> mapsProvider,
            ILobbyAccountSession matchmaking = null,
            Func<bool> tryStartTraining = null,
            ILoadoutService loadout = null,
            IWeaponCatalogService weaponCatalog = null)
        {
            _meta = meta ?? throw new ArgumentNullException(nameof(meta));
            _mapsProvider = mapsProvider ?? throw new ArgumentNullException(nameof(mapsProvider));
            _matchmaking = matchmaking;
            _tryStartTraining = tryStartTraining;
            _loadout = loadout;
            _weaponCatalog = weaponCatalog;
        }

        public bool TryStartTrainingRange() => _tryStartTraining?.Invoke() == true;

        protected override void OnInit(IUIData data)
        {
            AddSubPresenter(new LobbyTopBarSubPresenter(PageIds.Page_Lobby, View));
        }

        protected override void OnShow(IUIData data)
        {
            _closed = false;
            _entering = false;
            _statusKey = null;
            _roomsOpen = false;
            _createOpen = false;
            _quickEnterInteractable = true;
            _quickEnterLabelKey = "UI.Lobby.QuickEnter";
            _quickEnterCustomLabel = null;
            _confirmCreateInteractable = true;
            _refreshAccum = 0f;
            _matchmakingTicketId = null;
            _matchPollPending = false;
            _matchPollAccum = 0f;
            _selectedMapIndex = 0;

            View.SetStaticLabels(_meta.AccountId);
            View.ClearRooms();
            View.ResetStageCharacter();

            SetupCreateParams(_mapsProvider());

            Action onTrainingRange = () => TryStartTrainingRange();
            View.QuickMatchClicked += OnQuickMatchClicked;
            View.RoomsToggled += OnRoomsToggle;
            View.CreateToggled += OnCreateToggle;
            View.ConfirmCreateClicked += OnConfirmCreate;
            View.EnterRoomClicked += Enter;
            View.MapSelectionChanged += OnMapSelectionChanged;
            View.TrainingRangeClicked += onTrainingRange;
            View.CharacterTapped += OnCharacterTapped;
            TrackUnbind(() =>
            {
                View.QuickMatchClicked -= OnQuickMatchClicked;
                View.RoomsToggled -= OnRoomsToggle;
                View.CreateToggled -= OnCreateToggle;
                View.ConfirmCreateClicked -= OnConfirmCreate;
                View.EnterRoomClicked -= Enter;
                View.MapSelectionChanged -= OnMapSelectionChanged;
                View.TrainingRangeClicked -= onTrainingRange;
                View.CharacterTapped -= OnCharacterTapped;
            });
            OnDomainEvent<LoadoutChangedEvent>(OnLoadoutChanged);

            if (_loadout != null && _loadout.IsConfigured && !_loadout.IsLoaded)
                _loadout.RefreshAsync(DisplayToken).ForgetLogged("LobbyPresenter.loadoutRefresh");

            RefreshLoadoutPreview();
            PushState();
            RefreshRooms();
        }

        protected override void OnUpdate(float deltaTime)
        {
            View.TickStagePresentation();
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
            View.ResetStageCharacter();
            RefreshLoadoutPreview();
            _refreshAccum = 0f;
            RefreshRooms();
        }

        protected override void OnHide()
        {
            _entering = false;
            _closed = true;
            _matchmakingTicketId = null;
            _matchPollPending = false;
            View.ResetStageCharacter();
            View.ClearRooms();
        }

        private void SetupCreateParams(IReadOnlyList<LobbyMapOption> maps)
        {
            _maps = maps ?? Array.Empty<LobbyMapOption>();
            var mapNames = new string[_maps.Count];
            for (int i = 0; i < _maps.Count; i++) mapNames[i] = _maps[i].Name;

            var countLabels = new string[PlayerCounts.Length];
            for (int i = 0; i < PlayerCounts.Length; i++)
            {
                int count = PlayerCounts[i];
                countLabels[i] = Locale != null
                    ? Locale.Format("UI.Lobby.PlayersOption", count)
                    : count.ToString(CultureInfo.InvariantCulture);
            }

            View.SetCreateOptions(mapNames, countLabels);
            View.RenderMapPreview(MapIdAt(_selectedMapIndex));
        }

        private void OnMapSelectionChanged(int mapIndex)
        {
            _selectedMapIndex = mapIndex;
            View.RenderMapPreview(MapIdAt(_selectedMapIndex));
        }

        private void OnRoomsToggle(bool open)
        {
            _roomsOpen = open;
            if (open)
                _createOpen = false;
            PushState();
            if (!open) return;
            _refreshAccum = 0f;
            RefreshRooms();
        }

        private void OnCreateToggle(bool open)
        {
            _createOpen = open;
            if (open)
                _roomsOpen = false;
            PushState();
            if (!open) return;
            View.RenderMapPreview(MapIdAt(_selectedMapIndex));
        }

        private void OnCharacterTapped()
        {
            if (Form.State != UIFormState.Active || _closed || _entering || _roomsOpen || _createOpen) return;
            View.GreetStageCharacter();
        }

        private void OnLoadoutChanged(LoadoutChangedEvent _)
        {
            if (!_closed) RefreshLoadoutPreview();
        }

        private void RefreshLoadoutPreview()
        {
            int activeIdx = _loadout != null ? _loadout.ActivePresetIndex : 0;
            int primaryId = _loadout != null
                ? _loadout.ActivePreset.PrimaryWeaponId
                : (_weaponCatalog != null ? _weaponCatalog.GetSlotDefaultId(LoadoutRules.PrimarySlot) : 0);
            int secondaryId = _loadout != null
                ? _loadout.ActivePreset.SecondaryWeaponId
                : (_weaponCatalog != null ? _weaponCatalog.GetSlotDefaultId(LoadoutRules.SecondarySlot) : 9);
            int meleeId = _weaponCatalog != null ? _weaponCatalog.GetSlotDefaultId(LoadoutRules.MeleeSlot) : 8;

            _loadoutTitle = $"出战配枪 · 方案{activeIdx + 1}";
            string pName = _weaponCatalog != null && _weaponCatalog.TryGetWeapon(primaryId, out WeaponDisplayInfo pi) ? pi.Name : $"#{primaryId}";
            string sName = _weaponCatalog != null && _weaponCatalog.TryGetWeapon(secondaryId, out WeaponDisplayInfo si) ? si.Name : $"#{secondaryId}";
            string mName = _weaponCatalog != null && _weaponCatalog.TryGetWeapon(meleeId, out WeaponDisplayInfo mi) ? mi.Name : "战术匕首";
            _loadoutSummary = $"主武：{pName}  |  副武：{sName}\n近战：{mName}  |  投掷：未开放";

            PushState();
            View.ShowStageWeapon(primaryId, _weaponCatalog, DisplayToken);
        }

        private void SetStatus(string key)
        {
            if (string.Equals(_statusKey, key, StringComparison.Ordinal)) return;
            _statusKey = key;
            PushState();
        }

        private void RefreshRooms()
        {
            if (_closed || _entering || _refreshPending) return;
            if (!_meta.IsConfigured)
            {
                SetStatus("UI.Login.NoServer");
                return;
            }
            _refreshPending = true;
            RefreshRoomsAsync().ForgetLogged("LobbyPresenter.refresh");
        }

        private async UniTask RefreshRoomsAsync()
        {
            int generation = DisplayGeneration;
            MetaCall<IReadOnlyList<MetaRoomRow>> result;
            try { result = await _meta.ListRoomsAsync(DisplayToken); }
            catch (OperationCanceledException) { _refreshPending = false; return; }
            catch (Exception ex)
            {
                Log.Error("房间列表查询失败:" + ex.Message, GameLogTags.Meta);
                result = MetaCall<IReadOnlyList<MetaRoomRow>>.Fail("Internal");
            }

            _refreshPending = false;
            if (_closed || _entering || !IsDisplayCurrent(generation)) return;
            if (!result.Ok)
            {
                SetStatus("UI.Lobby.ListFailed");
                return;
            }
            int count = result.Value != null ? result.Value.Count : 0;
            SetStatus(count == 0 ? "UI.Lobby.RoomEmpty" : "UI.Lobby.Ready");
            View.RenderRooms(result.Value);
        }

        private void Enter(string roomId)
        {
            if (_entering) return;
            if (!_meta.IsConfigured)
            {
                SetStatus("UI.Login.NoServer");
                return;
            }
            _entering = true;
            _quickEnterInteractable = false;
            _statusKey = "UI.Lobby.Allocating";
            PushState();
            EnterAsync(roomId ?? string.Empty).ForgetLogged("LobbyPresenter.enter");
        }

        private async UniTask EnterAsync(string roomId)
        {
            int generation = DisplayGeneration;
            MetaCall<string> result;
            try
            {
                result = string.IsNullOrEmpty(roomId)
                    ? await _meta.QuickEnterAsync(DisplayToken)
                    : await _meta.EnterRoomAsync(roomId, DisplayToken);
            }
            catch (OperationCanceledException)
            {
                if (IsDisplayCurrent(generation)) _entering = false;
                return;
            }
            catch (Exception ex)
            {
                Log.Error("进房失败:" + ex.Message, GameLogTags.Meta);
                result = MetaCall<string>.Fail("Internal");
            }

            if (!IsDisplayCurrent(generation)) return;
            _entering = false;
            _quickEnterInteractable = true;
            if (result.Ok)
            {
                PushState();
                Replace(PageIds.Page_Room, new RoomPageData(result.Value));
                return;
            }
            _statusKey = "UI.Lobby.EnterFailed";
            PushState();
            ShowToast(Translate("UI.Lobby.EnterFailed"));
        }

        private void OnConfirmCreate(int mapIndex, int playerCountIndex)
        {
            if (_entering) return;
            if (!_meta.IsConfigured)
            {
                SetStatus("UI.Login.NoServer");
                return;
            }
            _entering = true;
            _confirmCreateInteractable = false;
            _statusKey = "UI.Lobby.Creating";
            PushState();
            int mapId = MapIdAt(mapIndex);
            int expectedPlayers = playerCountIndex >= 0 && playerCountIndex < PlayerCounts.Length
                ? PlayerCounts[playerCountIndex]
                : 0;
            CreateRoomAsync(mapId, expectedPlayers).ForgetLogged("LobbyPresenter.create");
        }

        private async UniTask CreateRoomAsync(int mapId, int expectedPlayers)
        {
            int generation = DisplayGeneration;
            MetaCall<string> result;
            try { result = await _meta.CreateRoomAsync(mapId, expectedPlayers, DisplayToken); }
            catch (OperationCanceledException)
            {
                if (IsDisplayCurrent(generation)) _entering = false;
                return;
            }
            catch (Exception ex)
            {
                Log.Error("建房失败:" + ex.Message, GameLogTags.Meta);
                result = MetaCall<string>.Fail("Internal");
            }

            if (!IsDisplayCurrent(generation)) return;
            _entering = false;
            _confirmCreateInteractable = true;
            if (result.Ok)
            {
                PushState();
                Replace(PageIds.Page_Room, new RoomPageData(result.Value));
                return;
            }
            _statusKey = "UI.Lobby.CreateFailed";
            PushState();
            ShowToast(Translate("UI.Lobby.CreateFailed"));
        }

        private void OnQuickMatchClicked()
        {
            if (_entering) return;
            if (_matchmaking == null)
            {
                Enter(string.Empty);
                return;
            }
            if (!_meta.IsConfigured)
            {
                SetStatus("UI.Login.NoServer");
                return;
            }
            if (!string.IsNullOrEmpty(_matchmakingTicketId))
            {
                CancelMatchmakingAsync(_matchmakingTicketId).ForgetLogged("LobbyPresenter.matchCancel");
                return;
            }
            EnqueueQuickMatchAsync().ForgetLogged("LobbyPresenter.quickMatch");
        }

        private async UniTask EnqueueQuickMatchAsync()
        {
            int generation = DisplayGeneration;
            _quickEnterInteractable = false;
            PushState();
            var call = await _matchmaking.EnqueueAsync(modeId: 1, partyId: null, DisplayToken);
            if (_closed || !IsDisplayCurrent(generation)) return;
            _quickEnterInteractable = true;
            if (!call.Ok)
            {
                PushState();
                ShowToast(MetaFailure.GetReason(call.Failure));
                return;
            }
            HandleMatchmakingStatus(call.Value);
        }

        private async UniTask CancelMatchmakingAsync(string ticketId)
        {
            int generation = DisplayGeneration;
            _quickEnterInteractable = false;
            PushState();
            await _matchmaking.CancelAsync(ticketId, DisplayToken);
            if (_closed || !IsDisplayCurrent(generation)) return;
            _matchmakingTicketId = null;
            _quickEnterInteractable = true;
            _quickEnterCustomLabel = null;
            _quickEnterLabelKey = "UI.Lobby.QuickEnter";
            PushState();
        }

        private void PollMatchmaking()
        {
            if (_closed || _entering || _matchPollPending || string.IsNullOrEmpty(_matchmakingTicketId) || _matchmaking == null)
                return;
            _matchPollPending = true;
            PollMatchmakingAsync().ForgetLogged("LobbyPresenter.matchPoll");
        }

        private async UniTask PollMatchmakingAsync()
        {
            int generation = DisplayGeneration;
            try
            {
                var call = await _matchmaking.PollStatusAsync(DisplayToken);
                if (_closed || !IsDisplayCurrent(generation)) return;
                if (call.Ok) HandleMatchmakingStatus(call.Value);
            }
            finally
            {
                _matchPollPending = false;
            }
        }

        private void HandleMatchmakingStatus(MatchStatusView status)
        {
            if (string.Equals(status.Status, "matched", StringComparison.Ordinal) && !string.IsNullOrEmpty(status.RoomId))
            {
                _matchmakingTicketId = null;
                _quickEnterCustomLabel = null;
                _quickEnterLabelKey = "UI.Lobby.QuickEnter";
                PushState();
                if (status.HasJoinTicket)
                {
                    BattleLaunchResult launch = _meta.EnterMatchWithTicket(status.Address, status.RoomId, status.Ticket);
                    if (!launch.Ok)
                        ShowToast(Translate("UI.Lobby.EnterFailed"));
                }
                else
                {
                    Enter(status.RoomId);
                }
                return;
            }
            if (string.Equals(status.Status, "queued", StringComparison.Ordinal))
            {
                _matchmakingTicketId = status.TicketId;
                _matchPollAccum = 0f;
                _quickEnterCustomLabel = "取消匹配 (排队中...)";
                PushState();
                return;
            }
            _matchmakingTicketId = null;
            _quickEnterCustomLabel = null;
            _quickEnterLabelKey = "UI.Lobby.QuickEnter";
            PushState();
        }

        private void PushState()
        {
            var state = new LobbyViewState(
                _roomsOpen,
                _createOpen,
                _statusKey,
                _quickEnterInteractable,
                _quickEnterLabelKey,
                _quickEnterCustomLabel,
                _confirmCreateInteractable,
                _loadoutTitle,
                _loadoutSummary);
            View.RenderState(in state);
        }

        private int MapIdAt(int index)
            => _maps != null && index >= 0 && index < _maps.Count ? _maps[index].Id : 0;
    }
}
