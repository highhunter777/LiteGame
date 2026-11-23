using LiteGame.Battle.World.View.Presentation.Assembly;
using LiteSim.Combat.Config;
using LiteSim.Combat;
using System;
using System.Collections;
using LiteFramework;
using LiteGame.App.Startup;
using LiteSim;
using LiteTesting;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using LiteGame.Battle.World.View;
using LiteGame.Battle.Dev.Session;
using LiteGame.App;
using LiteGame.App.GameFlow.Stages;
using LiteGame.App.GameFlow.Recovery;
using LiteGame.Bootstrap;
using LiteFramework.Core.Clock;
using LiteFramework.Core.Diagnostics;
using LiteFramework.Core.Fsm;
using LiteFramework.Hosting.Lifecycle;
using LiteGame.HotFramework.Audio;
using LiteFramework.Services.Content.Loading;
using LiteGame.HotFramework.Vfx.Handle;



namespace LiteGame.Tests.UI.PlayMode
{
    [Category(TestCategory.Contract)]
    public sealed class BattleSmokePlayModeTests
    {
        private const string BootScene = "Assets/Scenes/Boot.unity";
        private const float BootTimeout = 90f;        // 起服（资源/表/流程装配）
        private const float ZeroTimeout = 2f;         // 离场后计数归零的观察窗

        private GameEntry _entry;
        private CompositionRoot _root;
        private StageMachine<ProcedureId, ProcedureArgs> _fsm;

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            if (!SceneManager.GetSceneByPath(BootScene).isLoaded)
            {
                AsyncOperation load = SceneManager.LoadSceneAsync("Boot", LoadSceneMode.Additive);
                Assert.IsNotNull(load, "Boot 场景应可加载（build settings 唯一场景）");
                yield return load;
            }

            _entry = UnityEngine.Object.FindFirstObjectByType<GameEntry>();
            Assert.IsNotNull(_entry, "Boot 场景应挂引导件 GameEntry");
            Assert.IsFalse(_entry.GetComponent<DevStartupConfig>()?.DirectToTraining ?? false,
                "帧序测试需要从常规首屏启动");
            yield return WaitUntil(BootDone, BootTimeout, "引导未在限时内完成装配（ClientHost 失败/流水线卡住）");
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            TestModeRuntime.Current.AutoHeadshot = false;
            TestModeRuntime.Current.Active = false;

            CompositionRoot releasedRoot = _root;
            var releasedStats = _root?.Stats;
            IContentService releasedContent = _root?.Content;
            // 引导件 DontDestroyOnLoad：销毁它触发 AppLifetime 的优雅关闭（逆序模块关闭 + 根作用域释放）。
            if (_entry != null)
            {
                UnityEngine.Object.Destroy(_entry.gameObject);
                _entry = null;
                _root = null;
                _fsm = null;
            }
            for (int i = 0; i < 10; i++) yield return null;

            // A15a 释放探针：关停后组合根应已释放（根作用域 + 全部服务归零）
            Assert.IsNotNull(releasedRoot, "释放探针必须观测已创建的组合根");
            Assert.IsEmpty(releasedRoot.Stats, "关停后统计投影必须归零");
            Assert.IsEmpty(releasedStats, "旧统计视图不得继续持有已关闭服务");
            Assert.IsNull(releasedRoot.Entities, "关停后实体内核必须释放");
            Assert.IsNull(releasedRoot.PrefabLeases, "关停后prefab租约缓存必须释放");
            Assert.IsNull(releasedRoot.UI, "关停后UI根必须释放");
            Assert.IsNull(releasedRoot.Scenes, "关停后场景句柄必须释放");
            Assert.IsFalse(releasedContent.IsInitialized, "关停后内容服务必须关闭");

            Scene boot = SceneManager.GetSceneByPath(BootScene);
            if (boot.isLoaded)
            {
                AsyncOperation unload = SceneManager.UnloadSceneAsync(boot);
                if (unload != null) yield return unload;
            }
        }

        private sealed class FrameSignal { }

        [UnityTest]
        public IEnumerator 显式帧序_同一真实间隔_帧内取消后不再驱动时钟()
        {
            var dispatcher = _root.Infrastructure.Dispatcher;
            var world = _root.WorldClock;
            var ui = _root.UIClock;
            var events = _root.Events;
            bool observed = false;
            float expectedWorldDelta = 0, expectedUIDelta = 0;
            float beforeWorld = 0, beforeUI = 0;
            using (events.Subscribe<FrameSignal>(_ =>
            {
                Assert.AreEqual(expectedWorldDelta, world.ScaledDelta);
                Assert.AreEqual(expectedUIDelta, ui.ScaledDelta);
                Assert.AreEqual(beforeWorld + expectedWorldDelta, world.Now, 1e-4f);
                Assert.AreEqual(beforeUI + expectedUIDelta, ui.Now, 1e-4f);
                observed = true;
            }))
            {
                dispatcher.Post(() =>
                {
                    beforeWorld = world.Now;
                    beforeUI = ui.Now;
                    var worldClock = (GameClock)world;
                    var uiClock = (GameClock)ui;
                    expectedWorldDelta = world.Paused ? 0f : Math.Min(Time.unscaledDeltaTime, worldClock.MaxDelta) * world.TimeScale;
                    expectedUIDelta = ui.Paused ? 0f : Math.Min(Time.unscaledDeltaTime, uiClock.MaxDelta) * ui.TimeScale;
                    events.PublishQueued(new FrameSignal());
                });
                yield return WaitUntil(() => observed, ZeroTimeout, "Dispatcher 到时钟再到 EventBus 的帧序未执行");
            }
            bool cancelled = false;
            dispatcher.Post(() =>
            {
                beforeWorld = world.Now;
                beforeUI = ui.Now;
                _entry.GetComponent<AppLifetime>().OnApplicationQuit();
                cancelled = true;
            });
            yield return WaitUntil(() => cancelled, ZeroTimeout, "未执行帧内取消");
            Assert.AreEqual(beforeWorld, world.Now, "帧内取消后不得再驱动 WorldClock");
            Assert.AreEqual(beforeUI, ui.Now, "帧内取消后不得再驱动 UIClock");
            yield return null;
            Assert.AreEqual(beforeWorld, world.Now, "根取消后下一帧同样停泵");
        }

        // ---- 辅助 ----

        private bool BootDone()
        {
            if (_entry == null) return false;
            if (_root == null)
            {
                if (!(_entry.Entry is ClientEntry product)) return false;
                _root = product.Composition;
            }
            if (_fsm == null) _fsm = _root.Procedures;
            return _fsm != null && _fsm.Started;
        }

        private static IEnumerator WaitUntil(Func<bool> condition, float timeoutSeconds, string failureMessage)
        {
            float deadline = Time.realtimeSinceStartup + timeoutSeconds;
            while (!condition())
            {
                if (Time.realtimeSinceStartup >= deadline) Assert.Fail(failureMessage + "（超时 " + timeoutSeconds + "s）");
                yield return null;
            }
        }
    }
}

namespace LiteGame.Tests.UI.PlayMode
{
    public sealed class B3fInputDevicePlayModeTests
    {
        private static string EvidenceDirectory => System.Environment.GetEnvironmentVariable("LITEGAME_TEST_EVIDENCE_DIR")
            ?? "Artifacts/input-device-tests";
        private readonly System.Collections.Generic.HashSet<int> _originalScenes = new System.Collections.Generic.HashSet<int>();
        private bool _ownsBoot;
        private bool _originalTestModeActive;
        private PlayModeInputLease _inputLease;

        [UnityEngine.TestTools.UnitySetUp]
        public System.Collections.IEnumerator RecordSceneOwnership()
        {
            _inputLease = new PlayModeInputLease();
            System.IO.Directory.CreateDirectory(EvidenceDirectory);
            _originalScenes.Clear(); _ownsBoot = false;
            for (int i = 0; i < UnityEngine.SceneManagement.SceneManager.sceneCount; i++)
                _originalScenes.Add(UnityEngine.SceneManagement.SceneManager.GetSceneAt(i).handle);
            _originalTestModeActive = global::LiteGame.Battle.Dev.Session.TestModeRuntime.Current.Active;
            yield return null;
        }

        [UnityEngine.TestTools.UnityTearDown]
        public System.Collections.IEnumerator ReleaseOwnedBootAndScenes()
        {
            _inputLease?.Dispose();
            if (_ownsBoot)
            {
                var ownedGame = UnityEngine.Object.FindFirstObjectByType<GameEntry>();
                if (ownedGame != null) UnityEngine.Object.Destroy(ownedGame.gameObject);
            }
            for (int i = 0; i < 15; i++) yield return null;
            var added = new System.Collections.Generic.List<UnityEngine.SceneManagement.Scene>();
            for (int i = 0; i < UnityEngine.SceneManagement.SceneManager.sceneCount; i++)
            {
                var scene = UnityEngine.SceneManagement.SceneManager.GetSceneAt(i);
                if (!_originalScenes.Contains(scene.handle)) added.Add(scene);
            }
            foreach (var scene in added)
                if (scene.IsValid() && scene.isLoaded)
                {
                    var unload = UnityEngine.SceneManagement.SceneManager.UnloadSceneAsync(scene);
                    if (unload != null) yield return unload;
                }
            global::LiteGame.Battle.Dev.Session.TestModeRuntime.Current.Active = _originalTestModeActive;
            for (int i = 0; i < UnityEngine.SceneManagement.SceneManager.sceneCount; i++)
                Assert.IsTrue(_originalScenes.Contains(UnityEngine.SceneManagement.SceneManager.GetSceneAt(i).handle), "Test-owned scene leaked");
        }

        [UnityEngine.TestTools.UnityTest]
        [Explicit("Run against built client content by full name.")]
        public System.Collections.IEnumerator ActualBootKeyboardPointerAndModalGateReachProductionSideEffects()
        {
            var adsObserver = new AdsReadOnlyObserver();
            const string bootPath = "Assets/Scenes/Boot.unity";
            var keyboard = _inputLease.AddDevice<UnityEngine.InputSystem.Keyboard>();
            var mouse = _inputLease.AddDevice<UnityEngine.InputSystem.Mouse>();
            GameEntry game = null;
            try
            {
                _inputLease.OnCleanup(() => adsObserver.Finish(EvidenceDirectory));
                adsObserver.Attach(keyboard, mouse);
                bool bootAbsent = !UnityEngine.SceneManagement.SceneManager.GetSceneByPath(bootPath).isLoaded;
                Assert.IsTrue(bootAbsent, "Requires isolated Boot ownership; existing scene is preserved");
                Assert.IsNull(UnityEngine.Object.FindFirstObjectByType<GameEntry>(), "Existing application is preserved");
                _ownsBoot = true;
                yield return UnityEngine.SceneManagement.SceneManager.LoadSceneAsync("Boot", UnityEngine.SceneManagement.LoadSceneMode.Additive);
                float deadline = UnityEngine.Time.realtimeSinceStartup + 100f;
                LiteGame.App.Startup.CompositionRoot root = null;
                UnityEngine.UI.Button train = null;
                UnityEngine.UI.Button offline = null;
                while (UnityEngine.Time.realtimeSinceStartup < deadline)
                {
                    game = UnityEngine.Object.FindFirstObjectByType<GameEntry>();
                    if (game?.Entry is ClientEntry entry && entry.Procedures.Current == ProcedureId.Main)
                    {
                        root = entry.Composition;
                        train = FindLiveButton("Btn_Train", false);
                        offline = FindLiveButton("Btn_Offline", false);
                        if (train != null || offline != null) break;
                    }
                    yield return null;
                }
                Assert.IsNotNull(root, "Boot must reach Main before selecting the shooting range");
                if (train == null)
                {
                    Assert.IsNotNull(offline, "Login must offer the offline entry");
                    yield return ClickAfterRaycast(offline, mouse);
                    while ((train = FindLiveButton("Btn_Train", false)) == null && UnityEngine.Time.realtimeSinceStartup < deadline)
                        yield return null;
                }
                Assert.IsNotNull(train, "Offline menu must offer the shooting range");
                yield return ClickAfterRaycast(train, mouse);

                deadline = UnityEngine.Time.realtimeSinceStartup + 100f;
                while (UnityEngine.Time.realtimeSinceStartup < deadline)
                {
                    adsObserver.Bind(root);
                    if (root != null && root.Procedures.Current == ProcedureId.Battle
                        && root.BattleViews.LastCreated is global::LiteGame.Battle.World.View.Presentation.Assembly.BattleViewRig built
                        && built.IsBuilt && built.EntityView.LocalEntityId != 0) break;
                    yield return null;
                }
                Assert.IsNotNull(root);
                Assert.AreEqual(ProcedureId.Battle, root.Procedures.Current);
                var rig = root.BattleViews.LastCreated as global::LiteGame.Battle.World.View.Presentation.Assembly.BattleViewRig;
                Assert.IsNotNull(rig); Assert.IsTrue(rig.IsBuilt);
                Assert.IsInstanceOf<LiteGame.Battle.Combat.Input.Presentation.NewInputIntentSource>(root.Input.Source);
                var playerCamera = System.Array.Find(UnityEngine.Object.FindObjectsByType<Cinemachine.CinemachineVirtualCamera>(
                    UnityEngine.FindObjectsInactive.Exclude, UnityEngine.FindObjectsSortMode.None), item => item.name == "Player Camera");
                var aimCamera = System.Array.Find(UnityEngine.Object.FindObjectsByType<Cinemachine.CinemachineVirtualCamera>(
                    UnityEngine.FindObjectsInactive.Exclude, UnityEngine.FindObjectsSortMode.None), item => item.name == "Aim Camera");
                Assert.IsNotNull(playerCamera); Assert.IsNotNull(aimCamera);
                Assert.IsNotNull(playerCamera.Follow, "Production camera must bind its real follow target");
                int aimPriority = aimCamera.Priority;
                adsObserver.Mark("battle-ready");
                var cameraBeforeMove = playerCamera.Follow.position;
                float yawBefore = root.Camera.LookYaw;
                float pitchBefore = root.Camera.LookPitch;
                UnityEngine.InputSystem.InputSystem.QueueDeltaStateEvent(mouse.delta, new UnityEngine.Vector2(36f, 12f));
                yield return null;
                yield return null;
                Assert.Greater(UnityEngine.Mathf.Abs(root.Camera.LookYaw - yawBefore), 0.001f, "Device delta must rotate production yaw");
                Assert.Greater(UnityEngine.Mathf.Abs(root.Camera.LookPitch - pitchBefore), 0.001f, "Device delta must rotate production pitch");
                var orbital = playerCamera.GetCinemachineComponent<Cinemachine.CinemachineOrbitalTransposer>();
                Assert.IsNotNull(orbital);
                float shoulderBefore = orbital.m_FollowOffset.x;
                Assert.Greater(UnityEngine.Mathf.Abs(shoulderBefore), 0.01f, "Scene must have a measurable shoulder offset");
                UnityEngine.InputSystem.InputSystem.QueueStateEvent(keyboard,
                    new UnityEngine.InputSystem.LowLevel.KeyboardState(UnityEngine.InputSystem.Key.Q));
                yield return null;
                yield return null;
                Assert.AreEqual(-shoulderBefore, orbital.m_FollowOffset.x, 0.001f, "Real Q must mirror the shoulder");
                UnityEngine.InputSystem.InputSystem.QueueStateEvent(keyboard, new UnityEngine.InputSystem.LowLevel.KeyboardState());
                yield return null;
                adsObserver.Mark("queue-right-press.before");
                UnityEngine.InputSystem.InputSystem.QueueStateEvent(mouse,
                    new UnityEngine.InputSystem.LowLevel.MouseState().WithButton(UnityEngine.InputSystem.LowLevel.MouseButton.Right));
                adsObserver.Mark("queue-right-press.after");
                yield return new UnityEngine.WaitForSecondsRealtime(0.5f);
                adsObserver.Check("assert-held-priority.before", aimCamera.Priority > playerCamera.Priority);
                Assert.Greater(aimCamera.Priority, playerCamera.Priority, "Held right mouse must give ADS priority after the production blend");
                adsObserver.Mark("queue-right-release.before");
                UnityEngine.InputSystem.InputSystem.QueueStateEvent(mouse, new UnityEngine.InputSystem.LowLevel.MouseState());
                adsObserver.Mark("queue-right-release.after");
                yield return new UnityEngine.WaitForSecondsRealtime(0.5f);
                adsObserver.Check("assert-release-priority.before", aimPriority == aimCamera.Priority);
                Assert.AreEqual(aimPriority, aimCamera.Priority, "Releasing right mouse must restore scene priority");
                adsObserver.Mark("assert-release-priority.passed");
                UnityEngine.InputSystem.InputSystem.QueueStateEvent(keyboard,
                    new UnityEngine.InputSystem.LowLevel.KeyboardState(UnityEngine.InputSystem.Key.Q));
                yield return null;
                yield return null;
                Assert.AreEqual(shoulderBefore, orbital.m_FollowOffset.x, 0.001f, "Second real Q must restore shoulder construction");
                UnityEngine.InputSystem.InputSystem.QueueStateEvent(keyboard, new UnityEngine.InputSystem.LowLevel.KeyboardState());
                yield return null;
                var before = rig.EntityView.LocalDisplayPosition;
                UnityEngine.InputSystem.InputSystem.QueueStateEvent(keyboard,
                    new UnityEngine.InputSystem.LowLevel.KeyboardState(UnityEngine.InputSystem.Key.W));
                yield return new UnityEngine.WaitForSecondsRealtime(0.6f);
                Assert.Greater(UnityEngine.Vector3.Distance(before, rig.EntityView.LocalDisplayPosition), 0.15f,
                    "Actual keyboard must move actual local view through production sampling/prediction");
                Assert.Greater(UnityEngine.Vector3.Distance(cameraBeforeMove, playerCamera.Follow.position), 0.15f,
                    "Camera follow target must advance with actual keyboard movement through rendered frames");
                Assert.Less(UnityEngine.Vector3.Distance(root.Camera.Focus, rig.EntityView.LocalDisplayPosition), 0.2f,
                    "Production camera focus must follow the local rendered character");
                UnityEngine.InputSystem.InputSystem.QueueStateEvent(keyboard, new UnityEngine.InputSystem.LowLevel.KeyboardState());
                yield return null;
                int shots = rig.Hud.Crosshair.ShotPulseCount;
                UnityEngine.InputSystem.InputSystem.QueueStateEvent(mouse,
                    new UnityEngine.InputSystem.LowLevel.MouseState().WithButton(UnityEngine.InputSystem.LowLevel.MouseButton.Left));
                yield return new UnityEngine.WaitForSecondsRealtime(0.5f);
                UnityEngine.InputSystem.InputSystem.QueueStateEvent(mouse, new UnityEngine.InputSystem.LowLevel.MouseState());
                yield return null;
                Assert.Greater(rig.Hud.Crosshair.ShotPulseCount, shots, "Actual mouse must produce shot feedback");
                var menu = FindLiveButton("Button_Settings");
                AssertRaycast(menu);
                Assert.AreEqual(UnityEngine.CursorLockMode.Locked, UnityEngine.Cursor.lockState,
                    "Battle control owns a locked pointer; the production menu entry is ESC");
                UnityEngine.InputSystem.InputSystem.QueueStateEvent(keyboard,
                    new UnityEngine.InputSystem.LowLevel.KeyboardState(UnityEngine.InputSystem.Key.Escape));
                yield return null;
                UnityEngine.InputSystem.InputSystem.QueueStateEvent(keyboard, new UnityEngine.InputSystem.LowLevel.KeyboardState());
                yield return null;
                deadline = UnityEngine.Time.realtimeSinceStartup + 15f;
                while ((!root.Input.IsBlocked || FindLiveButton("Btn_Close", false) == null) && UnityEngine.Time.realtimeSinceStartup < deadline) yield return null;
                Assert.IsTrue(root.Input.IsBlocked, "Real ESC must open the production menu and modal input gate");
                Assert.AreEqual(UnityEngine.CursorLockMode.None, UnityEngine.Cursor.lockState, "Modal must unlock the production pointer");
                var settingsPage = FindLiveButton("Btn_Close").GetComponentInParent<global::LiteGame.Business.Settings.Preferences.Presentation.Page_SettingsLogic>();
                Assert.IsNotNull(settingsPage);
                var buttons = settingsPage.GetComponentsInChildren<UnityEngine.UI.Button>(false);
                int checkedButtons = 0;
                foreach (var button in buttons)
                {
                    if (!button.IsActive() || !button.IsInteractable()) continue;
                    AssertRaycast(button); checkedButtons++;
                }
                Assert.Greater(checkedButtons, 0);
                UnityEngine.InputSystem.InputSystem.QueueStateEvent(keyboard,
                    new UnityEngine.InputSystem.LowLevel.KeyboardState(UnityEngine.InputSystem.Key.W));
                yield return new UnityEngine.WaitForSecondsRealtime(0.3f);
                Assert.AreEqual(0f, root.Input.Pending.MoveX);
                Assert.AreEqual(0f, root.Input.Pending.MoveZ);
                UnityEngine.InputSystem.InputSystem.QueueStateEvent(keyboard, new UnityEngine.InputSystem.LowLevel.KeyboardState());
                UnityEngine.ScreenCapture.CaptureScreenshot(System.IO.Path.Combine(EvidenceDirectory, "actual-input-settings.png"));
                yield return null;
                yield return ClickAfterRaycast(FindLiveButton("Btn_Close"), mouse);
                deadline = UnityEngine.Time.realtimeSinceStartup + 15f;
                while (root.Input.IsBlocked && UnityEngine.Time.realtimeSinceStartup < deadline) yield return null;
                Assert.IsFalse(root.Input.IsBlocked, "Pointer close must restore production input");
                Assert.AreEqual(UnityEngine.CursorLockMode.Locked, UnityEngine.Cursor.lockState, "Closing the modal must restore battle pointer ownership");
                before = rig.EntityView.LocalDisplayPosition;
                UnityEngine.InputSystem.InputSystem.QueueStateEvent(keyboard,
                    new UnityEngine.InputSystem.LowLevel.KeyboardState(UnityEngine.InputSystem.Key.W));
                yield return new UnityEngine.WaitForSecondsRealtime(0.4f);
                UnityEngine.InputSystem.InputSystem.QueueStateEvent(keyboard, new UnityEngine.InputSystem.LowLevel.KeyboardState());
                Assert.Greater(UnityEngine.Vector3.Distance(before, rig.EntityView.LocalDisplayPosition), 0.1f);
                UnityEngine.ScreenCapture.CaptureScreenshot(System.IO.Path.Combine(EvidenceDirectory, "actual-input-battle.png"));
                yield return null;
                adsObserver.Complete();

                UnityEngine.InputSystem.InputSystem.QueueStateEvent(keyboard,
                    new UnityEngine.InputSystem.LowLevel.KeyboardState(UnityEngine.InputSystem.Key.Escape));
                yield return null;
                UnityEngine.InputSystem.InputSystem.QueueStateEvent(keyboard, new UnityEngine.InputSystem.LowLevel.KeyboardState());
                yield return null;
                deadline = UnityEngine.Time.realtimeSinceStartup + 15f;
                while (FindLiveButton("Btn_ExitMatch", false) == null && UnityEngine.Time.realtimeSinceStartup < deadline)
                    yield return null;
                yield return ClickAfterRaycast(FindLiveButton("Btn_ExitMatch"), mouse);

                deadline = UnityEngine.Time.realtimeSinceStartup + 15f;
                while (FindLiveButton("Button_Ok", false) == null && UnityEngine.Time.realtimeSinceStartup < deadline)
                    yield return null;
                yield return ClickAfterRaycast(FindLiveButton("Button_Ok"), mouse);

                deadline = UnityEngine.Time.realtimeSinceStartup + 30f;
                while ((root.Procedures.Current != ProcedureId.Main || FindLiveButton("Btn_Train", false) == null)
                    && UnityEngine.Time.realtimeSinceStartup < deadline)
                    yield return null;
                Assert.AreEqual(ProcedureId.Main, root.Procedures.Current, "Confirmed exit must return to Main");
                Assert.IsNotNull(FindLiveButton("Btn_Train", false), "Confirmed exit must restore the offline menu");
            }
            finally
            {
                try
                {
                    adsObserver.Finish(EvidenceDirectory);
                }
                finally
                {
                    _inputLease.Dispose();
                }
            }
        }

        // Opt-in, bounded numeric snapshots; serialize only after callbacks are detached.
        private sealed class AdsReadOnlyObserver
        {
            private const int Capacity = 4096;
            private const string EnablePath = "Artifacts/client-quality-four-batches/test/enable-ads-observation";
            private readonly Sample[] _samples = new Sample[Capacity];
            private readonly System.Collections.Generic.List<string> _stages = new System.Collections.Generic.List<string>();
            private static readonly System.Reflection.BindingFlags PrivateInstance = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic;
            private static readonly System.Reflection.FieldInfo ActionsField = typeof(LiteGame.Battle.Combat.Input.Presentation.NewInputIntentSource).GetField("_actions", PrivateInstance);
            private CompositionRoot _root;
            private UnityEngine.InputSystem.Mouse _mouse;
            private UnityEngine.InputSystem.InputAction _aim;
            private Cinemachine.CinemachineVirtualCamera _playerCamera, _aimCamera;
            private object _gate;
            private System.Reflection.FieldInfo _held, _previous, _onSeconds, _defer;
            private bool _enabled, _active, _complete, _finished;
            private int _count, _dropped, _stage, _errors, _mouseId, _keyboardId, _assetId;
            private long _ticks, _maxTicks, _started;
            private string _actionId, _sourceType, _error;
            private Sample _firstFailure;
            private bool _hasFailure;

            [Serializable] private struct Sample
            {
                public int ordinal, frame, renderFrame, phase, stage, inputUpdate, activeDevice;
                public double realtime;
                public float delta, mouseRight, actionValue, gateOnSeconds, gateDefer;
                public bool actionEnabled, actionPressed, pendingAim, blocked, simAim, authorityAim, viewAim, gateHeld, gateRaw;
                public int simFrame, authorityFrame, snapshotFrame, viewFrame, playerPriority, aimPriority;
                public long entity, reconcile;
            }
            [Serializable] private sealed class Evidence
            {
                public string schema = "input-ads-readonly-v2";
                public bool enabled, completed, sourceActionProven, hasFirstFailure;
                public int sampleCapacity, samplesCaptured, dropped, observationErrors, testMouseId, testKeyboardId, sourceAssetInstanceId;
                public string sourceType, sourceActionId, error;
                public double captureTotalMilliseconds, captureMaxMilliseconds, elapsedMilliseconds;
                public string[] stages;
                public Sample firstFailure;
                public Sample[] samples;
            }
            internal void Attach(UnityEngine.InputSystem.Keyboard keyboard, UnityEngine.InputSystem.Mouse mouse)
            {
                _enabled = System.IO.File.Exists(EnablePath);
                if (!_enabled) return;
                _mouse = mouse; _mouseId = mouse.deviceId; _keyboardId = keyboard.deviceId;
                _active = true; _started = System.Diagnostics.Stopwatch.GetTimestamp();
                UnityEngine.InputSystem.InputSystem.onAfterUpdate += AfterInput;
                UnityEngine.Rendering.RenderPipelineManager.beginFrameRendering += BeforeRender;
            }
            internal void Bind(CompositionRoot root)
            {
                if (!_active) return;
                _root = root;
                if (_aim == null && root?.Input?.Source is LiteGame.Battle.Combat.Input.Presentation.NewInputIntentSource source)
                {
                    var wrapper = ActionsField.GetValue(source) as LiteGame.Battle.Combat.Input.Presentation.PlayerInputActions;
                    _aim = wrapper?.GamePlay.Aim;
                    _actionId = _aim?.id.ToString(); _assetId = wrapper?.asset.GetInstanceID() ?? 0;
                    _sourceType = source.GetType().FullName;
                }
                if (_gate == null && root?.BattleViews?.LastCreated is BattleViewRig rig && rig.IsBuilt)
                {
                    var look = typeof(BattleViewRig).GetField("_lookController", PrivateInstance).GetValue(rig);
                    var driver = look.GetType().GetField("_aimBlend", PrivateInstance).GetValue(look);
                    _gate = driver.GetType().GetField("_gate", PrivateInstance).GetValue(driver);
                    var type = _gate.GetType(); _held = type.GetField("_held", PrivateInstance); _previous = type.GetField("_prevRaw", PrivateInstance);
                    _onSeconds = type.GetField("_onSeconds", PrivateInstance); _defer = type.GetField("_deferRemaining", PrivateInstance);
                    foreach (var camera in UnityEngine.Object.FindObjectsByType<Cinemachine.CinemachineVirtualCamera>(UnityEngine.FindObjectsInactive.Exclude, UnityEngine.FindObjectsSortMode.None))
                    { if (camera.name == "Player Camera") _playerCamera = camera; else if (camera.name == "Aim Camera") _aimCamera = camera; }
                }
            }
            internal void Mark(string stage)
            {
                if (!_active) return;
                if (_stages.Count < 32) { _stages.Add(stage); _stage = _stages.Count; }
                Capture(0);
            }
            internal void Check(string stage, bool satisfied)
            {
                Mark(stage);
                if (_active && !satisfied && !_hasFailure) { _firstFailure = Capture(3); _hasFailure = true; }
            }
            internal void Complete() { _complete = true; }
            private void AfterInput() { Capture(1); }
            private void BeforeRender(UnityEngine.Rendering.ScriptableRenderContext context, UnityEngine.Camera[] cameras) { Capture(2); }
            private Sample Capture(int phase)
            {
                if (!_active) return default;
                long started = System.Diagnostics.Stopwatch.GetTimestamp();
                var row = new Sample();
                try
                {
                    row.ordinal = _count + 1; row.frame = Time.frameCount; row.renderFrame = Time.renderedFrameCount;
                    row.realtime = Time.realtimeSinceStartupAsDouble; row.delta = Time.unscaledDeltaTime; row.phase = phase; row.stage = _stage;
                    row.inputUpdate = (int)UnityEngine.InputSystem.LowLevel.InputState.currentUpdateType;
                    row.mouseRight = _mouse?.rightButton.ReadValue() ?? 0f;
                    if (_aim != null)
                    { row.actionEnabled = _aim.enabled; row.actionPressed = _aim.IsPressed(); row.actionValue = _aim.ReadValue<float>(); row.activeDevice = _aim.activeControl?.device.deviceId ?? 0; }
                    if (_root?.Input != null)
                    { row.pendingAim = (_root.Input.Pending.Buttons & LiteSim.Input.SimInputFrame.ButtonAim) != 0; row.blocked = _root.Input.IsBlocked; }
                    var context = LiteGame.Battle.Dev.Diagnostics.BattleDiagnostics.Current;
                    row.simFrame = row.authorityFrame = row.snapshotFrame = row.viewFrame = -1;
                    if (context != null)
                    {
                        row.entity = context.LocalEntityId; row.reconcile = context.ReconcileCount; row.snapshotFrame = context.LastSnapshotFrame;
                        var state = context.Sim?.State;
                        if (state != null) { row.simFrame = state.Frame; if (state.TryResolve(row.entity, out int slot)) row.simAim = (state.Entities[slot].Flags & LiteSim.World.EntityFlags.Aiming) != 0; }
                        var authority = context.AuthorityState;
                        if (authority != null) { row.authorityFrame = authority.Frame; if (authority.TryResolve(row.entity, out int slot)) row.authorityAim = (authority.Entities[slot].Flags & LiteSim.World.EntityFlags.Aiming) != 0; }
                    }
                    var view = (_root?.BattleViews?.LastCreated as BattleViewRig)?.EntityView;
                    if (view != null) { row.viewFrame = view.RenderFrame; if (view.TryGetSlot(view.LocalEntityId, out int slot)) row.viewAim = view.IsAiming(slot); }
                    if (_gate != null)
                    { row.gateHeld = (bool)_held.GetValue(_gate); row.gateRaw = (bool)_previous.GetValue(_gate); row.gateOnSeconds = (float)_onSeconds.GetValue(_gate); row.gateDefer = (float)_defer.GetValue(_gate); }
                    row.playerPriority = _playerCamera != null ? _playerCamera.Priority : 0;
                    row.aimPriority = _aimCamera != null ? _aimCamera.Priority : 0;
                    _samples[_count % Capacity] = row; _count++; if (_count > Capacity) _dropped++;
                }
                catch (Exception failure) { _errors++; if (_error == null) _error = failure.GetType().Name + ": " + failure.Message; }
                finally { long elapsed = System.Diagnostics.Stopwatch.GetTimestamp() - started; _ticks += elapsed; _maxTicks = Math.Max(_maxTicks, elapsed); }
                return row;
            }
            internal void Finish(string directory)
            {
                if (_finished) return; _finished = true;
                if (_active && !_complete && !_hasFailure) { _firstFailure = Capture(4); _hasFailure = true; }
                if (_active)
                {
                    UnityEngine.InputSystem.InputSystem.onAfterUpdate -= AfterInput;
                    UnityEngine.Rendering.RenderPipelineManager.beginFrameRendering -= BeforeRender;
                    _active = false;
                }
                int length = Math.Min(_count, Capacity); var samples = new Sample[length];
                for (int i = 0; i < length; i++) samples[i] = _samples[(_count - length + i) % Capacity];
                double milliseconds = 1000d / System.Diagnostics.Stopwatch.Frequency;
                var evidence = new Evidence { enabled = _enabled, completed = _complete, sourceActionProven = _aim != null,
                    sampleCapacity = Capacity, samplesCaptured = _count, dropped = _dropped, observationErrors = _errors,
                    testMouseId = _mouseId, testKeyboardId = _keyboardId, sourceAssetInstanceId = _assetId,
                    sourceType = _sourceType, sourceActionId = _actionId, error = _error, stages = _stages.ToArray(),
                    captureTotalMilliseconds = _ticks * milliseconds, captureMaxMilliseconds = _maxTicks * milliseconds,
                    elapsedMilliseconds = _enabled ? (System.Diagnostics.Stopwatch.GetTimestamp() - _started) * milliseconds : 0,
                    hasFirstFailure = _hasFailure, firstFailure = _firstFailure, samples = samples };
                System.IO.Directory.CreateDirectory(directory);
                System.IO.File.WriteAllText(System.IO.Path.Combine(directory, "actual-input-ads-readonly.json"), UnityEngine.JsonUtility.ToJson(evidence, true));
            }
        }

        private static UnityEngine.UI.Button FindLiveButton(string name, bool required = true)
        {
            var buttons = UnityEngine.Object.FindObjectsByType<UnityEngine.UI.Button>(UnityEngine.FindObjectsInactive.Exclude,
                UnityEngine.FindObjectsSortMode.None);
            foreach (var button in buttons) if (button.name == name && button.IsActive() && button.IsInteractable()) return button;
            if (required) Assert.Fail("Missing active button " + name); return null;
        }

        private static UnityEngine.EventSystems.PointerEventData AssertRaycast(UnityEngine.UI.Button button)
        {
            UnityEngine.Canvas.ForceUpdateCanvases();
            var events = UnityEngine.EventSystems.EventSystem.current;
            Assert.IsNotNull(events);
            var rect = (UnityEngine.RectTransform)button.transform;
            var canvas = button.GetComponentInParent<UnityEngine.Canvas>();
            var camera = canvas.renderMode == UnityEngine.RenderMode.ScreenSpaceOverlay ? null : canvas.worldCamera;
            var pointer = new UnityEngine.EventSystems.PointerEventData(events) {
                position = UnityEngine.RectTransformUtility.WorldToScreenPoint(camera, rect.TransformPoint(rect.rect.center))
            };
            var hits = new System.Collections.Generic.List<UnityEngine.EventSystems.RaycastResult>();
            events.RaycastAll(pointer, hits);
            Assert.IsNotEmpty(hits, button.name);
            Assert.AreSame(button.gameObject, UnityEngine.EventSystems.ExecuteEvents.GetEventHandler<UnityEngine.EventSystems.IPointerClickHandler>(hits[0].gameObject),
                "Button center must be clickable: " + button.name);
            return pointer;
        }

        private System.Collections.IEnumerator ClickAfterRaycast(UnityEngine.UI.Button button,
            UnityEngine.InputSystem.Mouse mouse)
        {
            float inputDeadline = UnityEngine.Time.realtimeSinceStartup + 2f;
            while (UnityEngine.EventSystems.EventSystem.current?.currentInputModule == null
                && UnityEngine.Time.realtimeSinceStartup < inputDeadline)
                yield return null;

            var pointer = AssertRaycast(button);
            Assert.IsInstanceOf<UnityEngine.InputSystem.UI.InputSystemUIInputModule>(
                UnityEngine.EventSystems.EventSystem.current.currentInputModule);
            using (_inputLease.IsolateNativePointers())
            {
                UnityEngine.InputSystem.InputSystem.QueueStateEvent(mouse,
                    new UnityEngine.InputSystem.LowLevel.MouseState { position = pointer.position });
                yield return null;
                UnityEngine.InputSystem.InputSystem.QueueStateEvent(mouse,
                    new UnityEngine.InputSystem.LowLevel.MouseState { position = pointer.position }
                        .WithButton(UnityEngine.InputSystem.LowLevel.MouseButton.Left));
                yield return null;
                Assert.IsTrue(mouse.leftButton.isPressed);
                UnityEngine.InputSystem.InputSystem.QueueStateEvent(mouse,
                    new UnityEngine.InputSystem.LowLevel.MouseState { position = pointer.position });
                yield return null;
                Assert.IsFalse(mouse.leftButton.isPressed);
            }
        }

        [UnityEngine.TestTools.UnityTest]
        public System.Collections.IEnumerator DeviceEventsReachMigratedActionsAndIntentThenLifecycleReleasesAsset()
        {
            var keyboard = _inputLease.AddDevice<UnityEngine.InputSystem.Keyboard>();
            var mouse = _inputLease.AddDevice<UnityEngine.InputSystem.Mouse>();
            var actions = new LiteGame.Battle.Combat.Input.Presentation.PlayerInputActions();
            var asset = actions.asset;
            var source = new LiteGame.Battle.Combat.Input.Presentation.NewInputIntentSource(actions);
            var input = new LiteGame.Battle.Combat.Input.Logic.InputService();
            input.SetSource(source);
            try
            {
                Assert.IsTrue(actions.GamePlay.enabled);
                UnityEngine.InputSystem.InputSystem.QueueStateEvent(keyboard,
                    new UnityEngine.InputSystem.LowLevel.KeyboardState(UnityEngine.InputSystem.Key.W));
                UnityEngine.InputSystem.InputSystem.QueueStateEvent(mouse,
                    new UnityEngine.InputSystem.LowLevel.MouseState().WithButton(UnityEngine.InputSystem.LowLevel.MouseButton.Left));
                yield return null;
                input.SampleOnRenderFrame(default);
                Assert.IsTrue(input.TryTakeForSend(out var held));
                Assert.AreEqual(1f, held.MoveZ, 0.001f);
                Assert.AreEqual(LiteSim.Input.SimInputFrame.ButtonFire, held.Buttons & LiteSim.Input.SimInputFrame.ButtonFire);
                UnityEngine.InputSystem.InputSystem.QueueStateEvent(keyboard, new UnityEngine.InputSystem.LowLevel.KeyboardState());
                UnityEngine.InputSystem.InputSystem.QueueStateEvent(mouse, new UnityEngine.InputSystem.LowLevel.MouseState());
                yield return null;
                input.SampleOnRenderFrame(default);
                Assert.IsTrue(input.TryTakeForSend(out var released));
                Assert.AreEqual(0f, released.MoveZ);
                Assert.AreEqual(0u, released.Buttons & LiteSim.Input.SimInputFrame.ButtonFire);
                source.Dispose(); source.Dispose();
                Assert.IsFalse(actions.GamePlay.enabled);
                Assert.IsFalse(source.Sample(default).Handled);
                Assert.IsTrue(asset != null, "Borrowed asset ownership belongs to caller");
                actions.Dispose();
                yield return null;
                Assert.IsTrue(asset == null, "Real generated Dispose must destroy its asset in Play Mode");
            }
            finally
            {
                source.Dispose();
                if (asset != null) { actions.Disable(); actions.Dispose(); }
                _inputLease.Dispose();
            }
        }
    }
}
