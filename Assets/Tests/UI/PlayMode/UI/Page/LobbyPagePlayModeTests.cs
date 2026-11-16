using LiteGame.Lobby.Queries;
using LiteGame.Lobby.RoomFlow;
using System;
using System.Collections;
using System.Collections.Generic;
using System.Threading;
using Cysharp.Threading.Tasks;
using LiteFramework;
using LiteFramework.Services.Localization;
using LiteFramework.Services.UI.Form;
using LiteFramework.Services.UI.Navigation;
using LiteFramework.Services.UI.Service;
using LiteGame.Account.Http;
using LiteGame.App.Pages.Generated;
using LiteGame.Battle.Map;
using LiteGame.Battle.Session.Room;
using LiteGame.Lobby;
using LiteGame.Lobby.Presentation;
using LiteSim.Map;
using LiteTesting;
using LiteTesting.Unity;
using MetaWire;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.InputSystem.UI;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace LiteGame.Tests.UI.PlayMode.UI.Page
{
    [Category(TestCategory.Contract)]
    public sealed class LobbyPagePlayModeTests
    {
        private PlayModeTestScope _scope;
        private UIService _ui;
        private UINavigationController _nav;
        private FakeLobby _lobby;
        private FakeRoom _room;
        private Mouse _mouse;
        private readonly List<string> _toasts = new List<string>();
        private readonly List<InputDevice> _nativePointers = new List<InputDevice>();

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            _scope = new PlayModeTestScope(nameof(LobbyPagePlayModeTests));
            var init = TestContent.InitAsync();
            yield return Wait(init, 60f);
            _lobby = new FakeLobby();
            _room = new FakeRoom();
            _toasts.Clear();
            _ui = new UIService(UIPageCatalog.Instance, loadPrefab: LoadPrefab,
                localeProvider: () => new EchoLocale(),
                showToast: text => _toasts.Add(text),
                pageContextProvider: page => page.Id == PageIds.Page_Lobby
                    ? (object)new LobbyPageServices(_nav, _ui, _lobby, new FakeMaps())
                    : new RoomPageServices(_nav, _ui, _room, _room));
            _nav = new UINavigationController(_ui);
            PlayModeTicker.Attach(_scope.CreateGameObject("LobbyPageHost"), _ui.Tick);
            foreach (var device in InputSystem.devices)
            {
                if (!(device is Pointer) || !device.native || !device.enabled) continue;
                _nativePointers.Add(device);
                InputSystem.DisableDevice(device);
            }
            _mouse = InputSystem.AddDevice<Mouse>("LobbyPagePointer");
            yield return null;
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            if (_mouse != null && _mouse.added) InputSystem.RemoveDevice(_mouse);
            _mouse = null;
            foreach (var device in _nativePointers)
                if (device.added) InputSystem.EnableDevice(device);
            _nativePointers.Clear();
            if (_ui != null) yield return Wait(_ui.ShutdownAsync(), 20f);
            _ui = null;
            yield return _scope.DisposeAsync();
        }

        [UnityTest]
        public IEnumerator CharacterPointerCyclesThreeLinesAndPooledShowResetsCycle()
        {
            var open = _nav.GoAsync(PageIds.Page_Lobby);
            yield return Wait(open, 20f);
            UIForm first = open.GetAwaiter().GetResult();
            var character = Node(first, "Btn_Character").GetComponent<Button>();
            foreach (int line in new[] { 2, 3, 1, 2 })
            {
                yield return Click(character);
                Assert.IsTrue(Node(first, "Cot_Bubble").gameObject.activeSelf);
                Assert.AreEqual("UI.Lobby.Bubble" + line, Node(first, "Txt_Bubble").GetComponent<Text>().text);
            }
            yield return Wait(_ui.CloseAsync(PageIds.Page_Lobby, UIService.CloseReason.User), 20f);
            var reopen = _nav.GoAsync(PageIds.Page_Lobby);
            yield return Wait(reopen, 20f);
            UIForm second = reopen.GetAwaiter().GetResult();
            Assert.AreSame(first, second, "必须验证缓存实例的OnShow复位");
            Assert.IsFalse(Node(second, "Cot_Bubble").gameObject.activeSelf);
            yield return Click(Node(second, "Btn_Character").GetComponent<Button>());
            Assert.AreEqual("UI.Lobby.Bubble2", Node(second, "Txt_Bubble").GetComponent<Text>().text);
        }

        [UnityTest]
        public IEnumerator CreatePanelPointerCancelDropdownSelectionAndConfirmReachNarrowPort()
        {
            var open = _nav.GoAsync(PageIds.Page_Lobby);
            yield return Wait(open, 20f);
            UIForm lobby = open.GetAwaiter().GetResult();
            Assert.IsFalse(Node(lobby, "Cot_CreateParams").gameObject.activeSelf);
            yield return Click(Node(lobby, "Btn_CreateRoom").GetComponent<Button>());
            Assert.IsTrue(Node(lobby, "Cot_CreateParams").gameObject.activeInHierarchy);
            yield return Click(Node(lobby, "Btn_CancelCreate").GetComponent<Button>());
            Assert.IsFalse(Node(lobby, "Cot_CreateParams").gameObject.activeSelf);
            Assert.AreEqual(0, _lobby.CreateCalls, "取消不得建房");
            yield return Click(Node(lobby, "Btn_CreateRoom").GetComponent<Button>());
            var map = Node(lobby, "Ddl_Map").GetComponent<Dropdown>();
            var players = Node(lobby, "Ddl_Players").GetComponent<Dropdown>();
            CollectionAssert.AreEqual(new[] { "Test map A", "Test map B" }, map.options.ConvertAll(option => option.text));
            Assert.AreEqual(4, players.options.Count);
            yield return SelectDropdown(map, 1);
            yield return SelectDropdown(players, 2);
            yield return Click(Node(lobby, "Btn_ConfirmCreate").GetComponent<Button>());
            yield return Until(() => _ui.IsOpen(PageIds.Page_Room), 20f, "建房成功应换到真实房间页");
            Assert.AreEqual(1, _lobby.CreateCalls);
            Assert.AreEqual(42, _lobby.MapId);
            Assert.AreEqual(6, _lobby.Players);
            Assert.IsFalse(_ui.IsOpen(PageIds.Page_Lobby));
            Assert.IsFalse(_room.IsOwner);
        }

        [UnityTest]
        public IEnumerator NonOwnerCannotRaycastStartOwnerReplayStartDenialAndLeaveRemainOperable()
        {
            var open = _nav.GoAsync(PageIds.Page_Room, new RoomPageData("room-pointer"));
            yield return Wait(open, 20f);
            UIForm form = open.GetAwaiter().GetResult();
            var start = Node(form, "Btn_StartMatch").GetComponent<Button>();
            Assert.IsFalse(start.gameObject.activeInHierarchy, "首次可交互帧之前OnShow必须隐藏非房主开局钮");
            AssertNotHit(start);
            _room.SetOwner(true);
            Assert.IsTrue(start.gameObject.activeInHierarchy, "房主事件同步更新");
            yield return Click(start);
            Assert.AreEqual(1, _room.StartCalls);
            Assert.IsFalse(start.interactable, "请求在途不得重复开局");
            _room.DenyStart();
            CollectionAssert.AreEqual(new[] { "UI.Room.StartDenied" }, _toasts);
            Assert.IsTrue(start.interactable, "服务端拒绝后恢复操作");
            yield return Click(start);
            Assert.AreEqual(2, _room.StartCalls);
            _room.SetOwner(false);
            Assert.IsFalse(start.gameObject.activeInHierarchy);
            AssertNotHit(start);
            yield return Click(Node(form, "Btn_Leave").GetComponent<Button>());
            Assert.AreEqual(1, _room.LeaveCalls, "真实指针应到达离房能力端口");
            yield return Wait(_ui.CloseAsync(PageIds.Page_Room, UIService.CloseReason.User), 20f);
            Assert.AreEqual(0, _room.OwnerListeners, "关闭必须退订房间事件");
            _room.SetOwner(true);
            var reopen = _nav.GoAsync(PageIds.Page_Room, new RoomPageData("room-reused"));
            yield return Wait(reopen, 20f);
            Assert.AreSame(form, reopen.GetAwaiter().GetResult());
            Assert.IsTrue(start.gameObject.activeInHierarchy, "重开读取当前房主事实");
            Assert.IsTrue(start.interactable, "池复用清除开局在途状态");
            yield return Click(start);
            Assert.AreEqual(3, _room.StartCalls);
        }

        private IEnumerator SelectDropdown(Dropdown dropdown, int value)
        {
            yield return Click(dropdown);
            yield return null;
            Toggle[] toggles = dropdown.GetComponentsInChildren<Toggle>(false);
            Assert.AreEqual(dropdown.options.Count, toggles.Length, "真下拉应展开全部选项");
            yield return Click(toggles[value]);
            yield return Until(() => dropdown.value == value, 5f, "指针选择未生效");
            yield return new WaitForSecondsRealtime(0.2f);
        }

        private IEnumerator Click(Selectable selectable)
        {
            Assert.IsTrue(selectable.IsActive() && selectable.IsInteractable());
            yield return null;
            Canvas.ForceUpdateCanvases();
            var pointer = PointerFor(selectable);
            var hits = new List<RaycastResult>();
            EventSystem.current.RaycastAll(pointer, hits);
            Assert.IsNotEmpty(hits, selectable.name + " 必须能命中");
            Assert.AreEqual(selectable.gameObject, ExecuteEvents.GetEventHandler<IPointerClickHandler>(hits[0].gameObject),
                selectable.name + " 必须是首个可点命中");
            Assert.IsInstanceOf<InputSystemUIInputModule>(EventSystem.current.currentInputModule);
            InputSystem.QueueStateEvent(_mouse, new MouseState { position = pointer.position });
            yield return null;
            InputSystem.QueueStateEvent(_mouse, new MouseState { position = pointer.position }.WithButton(MouseButton.Left));
            yield return null;
            Assert.IsTrue(_mouse.leftButton.isPressed);
            InputSystem.QueueStateEvent(_mouse, new MouseState { position = pointer.position });
            yield return null;
            Assert.IsFalse(_mouse.leftButton.isPressed);
        }

        private static PointerEventData PointerFor(Selectable selectable)
        {
            Assert.IsNotNull(EventSystem.current);
            var canvas = selectable.GetComponentInParent<Canvas>();
            var camera = canvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : canvas.worldCamera;
            var rect = (RectTransform)selectable.transform;
            return new PointerEventData(EventSystem.current)
            {
                position = RectTransformUtility.WorldToScreenPoint(camera, rect.TransformPoint(rect.rect.center)),
                button = PointerEventData.InputButton.Left,
            };
        }

        private static void AssertNotHit(Selectable selectable)
        {
            var hits = new List<RaycastResult>();
            EventSystem.current.RaycastAll(PointerFor(selectable), hits);
            foreach (var hit in hits)
                Assert.AreNotEqual(selectable.gameObject, ExecuteEvents.GetEventHandler<IPointerClickHandler>(hit.gameObject));
        }

        private static Transform Node(UIForm form, string name)
        {
            foreach (var node in form.Root.GetComponentsInChildren<Transform>(true))
                if (node.name == name) return node;
            Assert.Fail("缺少真实控件:" + name);
            return null;
        }

        private static IEnumerator Wait(UniTask task, float seconds)
        {
            yield return Until(() => task.Status != UniTaskStatus.Pending, seconds, "异步操作超时");
            task.GetAwaiter().GetResult();
        }

        private static IEnumerator Wait<T>(UniTask<T> task, float seconds)
        {
            yield return Until(() => task.Status != UniTaskStatus.Pending, seconds, "异步操作超时");
        }

        private static IEnumerator Until(Func<bool> condition, float seconds, string message)
        {
            float deadline = Time.realtimeSinceStartup + seconds;
            while (!condition() && Time.realtimeSinceStartup < deadline) yield return null;
            Assert.IsTrue(condition(), message);
        }

        private static async UniTask<IUIPrefabLease> LoadPrefab(string location, CancellationToken ct)
        {
            GameObject prefab = await TestContent.LoadAssetAsync<GameObject>(location, ct);
            Assert.IsNotNull(prefab, location);
            return UIPrefabLeases.Unowned(prefab);
        }

        private sealed class EchoLocale : ILocalizationService
        {
            public string Locale => "zh-CN";
            public event Action<string> OnLocaleChanged;
            public int MissingKeyCount => 0;
            public void SetLocale(string locale) => OnLocaleChanged?.Invoke(locale);
            public string Raw(string key) => key;
            public string Get(string key) => key;
            public string Format(string key, params object[] args) => key;
            public string FormatPlural(string key, long count, params object[] args) => key;
        }

        private sealed class FakeMaps : IMapProvider
        {
            public SimMapData GetMap(int mapId = 0) => null;
            public string ScenePath(int mapId) => string.Empty;
            public IReadOnlyList<string> ScenePaths() => Array.Empty<string>();
            public IReadOnlyList<MapOption> Options { get; } = new[] { new MapOption(11, "Test map A"), new MapOption(42, "Test map B") };
        }

        private sealed class FakeLobby : ILobbySession
        {
            public bool IsConfigured => true;
            public string AccountId => "account-pointer";
            public int CreateCalls, MapId, Players;
            public UniTask<MetaResult<IReadOnlyList<MetaRoomRow>>> ListRoomsAsync(CancellationToken ct = default)
                => UniTask.FromResult(MetaResult<IReadOnlyList<MetaRoomRow>>.Success(Array.Empty<MetaRoomRow>()));
            public UniTask<MetaResult<string>> CreateRoomAsync(int mapId, int expectedPlayers, CancellationToken ct = default)
            {
                CreateCalls++; MapId = mapId; Players = expectedPlayers;
                return UniTask.FromResult(MetaResult<string>.Success("room-created"));
            }
            public UniTask<MetaResult<string>> QuickEnterAsync(CancellationToken ct = default) => throw new NotSupportedException();
            public UniTask<MetaResult<string>> EnterRoomAsync(string roomId, CancellationToken ct = default) => throw new NotSupportedException();
            public UniTask<MetaResult<IReadOnlyList<MetaRecordRow>>> ListRecordsAsync(CancellationToken ct = default) => throw new NotSupportedException();
            public void LeaveMatch() => throw new NotSupportedException();
        }

        private sealed class FakeRoom : IRoomView, IRoomFlow
        {
            private Action<bool> _ownerChanged;
            public bool IsOwner { get; private set; }
            public int ExpectedPlayers => 6;
            public IReadOnlyList<RoomSeat> Seats { get; } = new[] { new RoomSeat(1, "Pointer player", true) };
            public int StartCalls, LeaveCalls;
            public int OwnerListeners => _ownerChanged?.GetInvocationList().Length ?? 0;
            public event Action<bool> OwnerChanged { add => _ownerChanged += value; remove => _ownerChanged -= value; }
            public event Action<IReadOnlyList<RoomSeat>> SeatsChanged { add { } remove { } }
            public event Action<string> StartMatchDenied;
            public void SetOwner(bool owner) { IsOwner = owner; _ownerChanged?.Invoke(owner); }
            public void RequestStartMatch() => StartCalls++;
            public void DenyStart() => StartMatchDenied?.Invoke("test-denied");
            public bool LeaveMatch() { LeaveCalls++; return true; }
            public UniTask<bool> LeaveMatchAsync(CancellationToken ct = default) => UniTask.FromResult(LeaveMatch());
            public UniTask<MetaCall<JoinTicketInfo>> EnterRoomAsync(string roomId, CancellationToken ct = default) => throw new NotSupportedException();
            public UniTask<MetaCall<JoinTicketInfo>> CreateRoomAsync(int mapId = 0, int expectedPlayers = 0, CancellationToken ct = default) => throw new NotSupportedException();
            public UniTask<MetaCall<JoinTicketInfo>> CreateRoomAsync(int mapId, int expectedPlayers, string template, string gmKey, CancellationToken ct = default) => throw new NotSupportedException();
        }
    }
}
