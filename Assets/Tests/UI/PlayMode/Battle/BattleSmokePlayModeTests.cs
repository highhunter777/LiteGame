using LiteGame.Battle.View.Assembly;
using LiteGame.Battle.View.Entities;
using LiteSim.Combat.Config;
using LiteSim.Combat;
using System;
using System.Collections;
using LiteFramework;
using LiteGame.App.Composition;
using LiteSim;
using LiteTesting;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using LiteGame.Settings;
using LiteGame.Battle.View;
using LiteGame.Battle.Dev.Session;
using LiteGame.App;
using LiteGame.App.Lifecycle;
using LiteGame.Bootstrap;
using LiteFramework.Core.Clock;
using LiteFramework.Core.Diagnostics;
using LiteFramework.Core.Fsm;
using LiteFramework.Hosting.Lifecycle;
using LiteFramework.Services.Audio;
using LiteFramework.Services.Content.Loading;
using LiteFramework.Services.Vfx.Handle;



namespace LiteGame.Tests.UI.PlayMode
{
    /// <summary>
    /// **对局全链冒烟**（批 2 · A12）：Boot.unity 起服 → 流程到 <see cref="ProcedureId.Main"/> → 开发桥 <see cref="TestModeRuntime.Requ。
    /// </summary>
    [Category(TestCategory.Contract)]
    public sealed class BattleSmokePlayModeTests
    {
        private const string BootScene = "Assets/Scenes/Boot.unity";
        private const float BootTimeout = 90f;        // 起服（资源/表/流程装配）
        private const float MainTimeout = 60f;        // 到主菜单
        private const float EnterTimeout = 60f;       // 进对局（建会话 + 加载场景 + 视图装配）
        private const float FireTimeout = 30f;        // 开火到首个表现事件
        private const float ExitTimeout = 45f;        // 离场回主菜单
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

            // 直入训练场关掉：本用例要走 RequestEnter 的**同一请求桥**（场景组件每帧把字段发布到
            // 静态读口，故先禁用组件、再落静态值——否则 ProcedureMain 会抢先自进对局，Main 阶段一闪而过）。
            var configs = UnityEngine.Object.FindObjectsByType<DevStartupConfig>(
                FindObjectsInactive.Include, FindObjectsSortMode.None);
            for (int i = 0; i < configs.Length; i++)
            {
                configs[i].DirectToTraining = false;
                configs[i].enabled = false;
            }
            DevStartupConfig.DirectToTrainingEnabled = false;

            _entry = UnityEngine.Object.FindFirstObjectByType<GameEntry>();
            Assert.IsNotNull(_entry, "Boot 场景应挂引导件 GameEntry");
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

        [UnityTest]
        public IEnumerator 对局全链冒烟_起服到进测试房到开火离场_组合根资源归零()
        {
            // ═══ ⓪ 装配归属（A15a）：12 项显式帧驱动序校验 + 视角偏好单实例（模块产物按归属表落位）═══
            AssertTickOrder();
            AssertLookPreferencesSingleInstance(_root);

            // ═══ ① 流程到主菜单（Started 与 Current 同判：只读 Current 会误命中枚举默认值 Launch）═══
            yield return WaitUntil(() => _fsm.Started && _fsm.Current == ProcedureId.Main, MainTimeout,
                "未能进入 Main 阶段（当前 " + _fsm.Current + "）");

            // ═══ ② 开发桥进本地测试房（生产路径唯一入口：ProcedureMain.OnUpdate 消费请求）═══
            TestModeRuntime.Current.RequestEnter();
            yield return WaitUntil(() => _fsm.Current == ProcedureId.Battle, EnterTimeout,
                "未能进入 Battle 阶段（当前 " + _fsm.Current + "）");

            // ═══ ③ 视图组：工厂端口取件（组合根构造）→ 等装配完成 ═══
            IBattleViewGroupFactory factory = _root.BattleViews;
            yield return WaitUntil(() => factory.LastCreated is BattleViewRig, EnterTimeout,
                "视图组工厂未产出装配件（LastCreated 一直为 null 或类型不符）");
            var rig = (BattleViewRig)factory.LastCreated;
            yield return WaitUntil(() => rig.IsBuilt, EnterTimeout, "视图组已创建但未完成 Attach（IsBuilt=false）");

            // 出场前断言：视图已建 + HUD 根件在场且在层 + 准心就位
            Assert.IsTrue(rig.IsBuilt, "③视图组应已建并接线");
            Assert.IsNotNull(rig.Hud, "③HUD 族装配器应在场");
            Assert.IsNotNull(rig.Hud.Root, "③HUD 根件应已实例化（缺 prefab 会静默降级为 null）");
            Assert.IsTrue(rig.Hud.Root.activeInHierarchy, "③HUD 根件应在层（Canvas 被禁用 = 玩家看不见 HUD）");
            Assert.IsNotNull(rig.Hud.Crosshair, "③准心驱动应就位");

            // ═══ ④ 开火：自瞄源（等价"玩家把准心压在敌人头上"）→ 四路表现各取一个在场证据 ═══
            var vfx = FindStat<VfxService>(_root.Stats);
            var audio = FindStat<AudioService>(_root.Stats);
            TestModeRuntime.Current.AutoHeadshot = true;
            yield return WaitUntil(() => rig.Hud.Crosshair.ShotPulseCount > 0, FireTimeout,
                "开火后准心未产生脉冲（输入源未替换/射击没走到 HUD 反馈）");
            yield return WaitUntil(() => audio.VoiceCount > 0, FireTimeout, "开火后无音效 voice 在场");
            yield return WaitUntil(() => vfx.ActiveCount > 0, FireTimeout, "开火后无世界 VFX 在场");
            yield return WaitUntil(() => rig.Feedback.DamageNumbers != null && rig.Feedback.DamageNumbers.ActiveCount > 0,
                FireTimeout, "命中后无伤害数字在场（飘字链路/开关）");

            // ═══ ⑤ 越肩几何（带容差）：相机在角色右后方，角度/水平距离/高度三档 ═══
            AssertOverShoulderGeometry(rig);

            // ═══ ⑥ 离场：只读组合根持有实例（rig/HUD 在本步被拆——读完计数即不得再触其成员）═══
            TestModeRuntime.Current.AutoHeadshot = false;      // 先停火：否则离场过渡期还在产新特效
            yield return null;
            TestModeRuntime.Current.RequestExit();
            yield return WaitUntil(() => _fsm.Current == ProcedureId.Main, ExitTimeout,
                "离场后未回到 Main 阶段（当前 " + _fsm.Current + "）");
            yield return WaitUntil(() => factory.LastCreated == null, ZeroTimeout,
                "离场后工厂仍持有视图组（装饰器 Dispose 未清最后创建口——视图可能泄漏）");
            if (vfx.ActiveCount != 0)
            {
                var snap = new System.Collections.Generic.Dictionary<string, string>();
                vfx.Snapshot(snap);
                var builder = new System.Text.StringBuilder();
                foreach (var pair in snap) builder.Append(pair.Key).Append('=').Append(pair.Value).Append("; ");
                Debug.Log("[BattleSmoke][PROBE] 离场后 vfx 未归零：" + builder);
            }
            yield return WaitUntil(() => vfx.ActiveCount == 0, ZeroTimeout,
                "离场后世界 VFX 未归零（仍有 " + vfx.ActiveCount + " 个活跃实例）");
            if (audio.VoiceCount != 0)
            {
                var snapA = new System.Collections.Generic.Dictionary<string, string>();
                audio.Snapshot(snapA);
                var builderA = new System.Text.StringBuilder();
                foreach (var pair in snapA) builderA.Append(pair.Key).Append('=').Append(pair.Value).Append("; ");
                Debug.Log("[BattleSmoke][PROBE] 离场后音效 voice 未归零：" + builderA);
            }
            yield return WaitUntil(() => audio.VoiceCount == 0, ZeroTimeout,
                "离场后音效 voice 未归零（仍有 " + audio.VoiceCount + " 个）");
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

        // ---- 装配归属（A15a）----

        /// <summary>显式帧入口必须依次驱动十二项，并原样透传真实帧间隔。</summary>
        private static void AssertTickOrder()
        {
            var method = typeof(CompositionRoot).GetMethod("Tick");
            byte[] il = method.GetMethodBody().GetILAsByteArray();
            var ticks = new System.Collections.Generic.List<string>();
            var codes = new System.Collections.Generic.Dictionary<short, System.Reflection.Emit.OpCode>();
            foreach (var field in typeof(System.Reflection.Emit.OpCodes).GetFields())
                if (field.GetValue(null) is System.Reflection.Emit.OpCode code) codes[code.Value] = code;
            System.Reflection.Emit.OpCode previous = default;
            string receiver = null;
            for (int i = 0; i < il.Length;)
            {
                short value = il[i++];
                if (value == 0xfe) value = (short)(0xfe00 | il[i++]);
                var code = codes[value];
                int operandStart = i;
                switch (code.OperandType)
                {
                    case System.Reflection.Emit.OperandType.InlineNone: break;
                    case System.Reflection.Emit.OperandType.ShortInlineBrTarget:
                    case System.Reflection.Emit.OperandType.ShortInlineI:
                    case System.Reflection.Emit.OperandType.ShortInlineVar: i++; break;
                    case System.Reflection.Emit.OperandType.InlineVar: i += 2; break;
                    case System.Reflection.Emit.OperandType.InlineI8:
                    case System.Reflection.Emit.OperandType.InlineR: i += 8; break;
                    case System.Reflection.Emit.OperandType.InlineSwitch:
                        i += 4 + 4 * BitConverter.ToInt32(il, i); break;
                    default: i += 4; break;
                }
                if (code == System.Reflection.Emit.OpCodes.Ldfld)
                    receiver = method.Module.ResolveField(BitConverter.ToInt32(il, operandStart)).Name;
                if (code == System.Reflection.Emit.OpCodes.Call || code == System.Reflection.Emit.OpCodes.Callvirt)
                {
                    var called = method.Module.ResolveMethod(BitConverter.ToInt32(il, operandStart));
                    if (called.Name.StartsWith("get_", StringComparison.Ordinal)) receiver = called.Name;
                    if (called.Name == "Tick")
                    {
                        Assert.AreEqual(System.Reflection.Emit.OpCodes.Ldarg_1, previous,
                            called.DeclaringType.Name + " 必须原样接收 realDelta");
                        ticks.Add(receiver);
                    }
                }
                previous = code;
            }
            CollectionAssert.AreEqual(new[]
            {
                "get_Dispatcher", "get_WorldClock", "get_UIClock", "_dotweenUIClockDriver",
                "_uiService", "_timelineRunner", "_vfxService", "_dialogs", "_toastTicker",
                "get_Events", "get_Commands", "_machine",
            }, ticks, "十二项显式帧调用的顺序发生变化");
            Assert.IsFalse(Array.Exists(typeof(CompositionRoot).GetFields(System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic),
                field => field.FieldType.FullName == "LiteFramework.FrameSchedule" || field.FieldType.FullName == "LiteFramework.ServiceContainer"),
                "生产组合根不得重新持有旧容器或调度器");
        }

        /// <summary>视角偏好**单实例**：设置门面与战斗域端口必须拿到同一对象；改灵敏度后端口读值同步
        /// （否则"设置页改值 → 对局不生效"是静默行为退化）。</summary>
        private static void AssertLookPreferencesSingleInstance(CompositionRoot root)
        {
            var settings = (ProductSettings)root.SettingsPage.Settings;
            var concrete = root.Look;
            LookPreferences preferences = root.Look;

            Assert.AreSame(concrete, preferences, "组合根必须暴露同一具体偏好实例");
            Assert.AreSame(concrete, settings.Look, "设置门面持有的偏好必须是设置段产出的那一份");

            float before = preferences.SensitivityMultiplier;
            float target = before >= 2.5f ? 1.5f : 2.5f;
            settings.SetLookSensitivity(target);
            Assert.AreEqual(settings.LookSensitivity, preferences.SensitivityMultiplier, 1e-4f,
                "改灵敏度后端口读值必须同步（Refresh 落在同一实例上）");
            settings.SetLookSensitivity(before);                 // 还原（后续用例按默认手感）
        }

        // ---- 断言细节 ----

        /// <summary>
        /// 越肩几何：相机位于角色**右**后方——肩偏角 ∈ [15°,45°]、水平距离 ∈ [1.5,4.0]m。
        /// </summary>
        private static void AssertOverShoulderGeometry(BattleViewRig rig)
        {
            Camera camera = Camera.main;
            Assert.IsNotNull(camera, "⑤场景应有主相机（投影面）");

            SimView view = rig.View.View;
            Assert.IsNotNull(view, "⑤视图组应已建 SimView");
            Assert.AreNotEqual(0L, view.LocalEntityId, "⑤本地实体应已对齐（LocalEntityId=0 表示未绑定）");

            Vector3 characterPos = view.LocalDisplayPosition;
            if (view.TryGetSlot(view.LocalEntityId, out int slot) && view.TryGetView(slot, out GameObject character)
                && character != null)
                characterPos = character.transform.position;

            Vector3 cameraPos = camera.transform.position;
            Vector3 delta = cameraPos - characterPos;
            var flat = new Vector3(delta.x, 0f, delta.z);
            float horizontal = flat.magnitude;

            // 参照系用**相机视线水平轴**而不是角色 transform.forward：角色 prefab 的模型朝向轴属美术资产约定 （实测该角色 view 的 forward 为 +X），拿它当"身后"方向会把 20° 的肩偏读成 155°。
            Vector3 viewForward = new Vector3(camera.transform.forward.x, 0f, camera.transform.forward.z).normalized;
            var behindAxis = -viewForward;
            var rightAxis = new Vector3(viewForward.z, 0f, -viewForward.x);   // cross(up, viewForward)
            var flatDir = horizontal > 0.01f ? flat.normalized : behindAxis;
            float shoulderAngle = Vector3.Angle(behindAxis, flatDir);
            float lateral = Vector3.Dot(flatDir, rightAxis);
            float aboveChest = cameraPos.y - (characterPos.y + CombatConfig.Geometry.HeadHitLine);

            Debug.Log("[BattleSmoke] 越肩几何：肩偏=" + shoulderAngle.ToString("0.0") + "度 横向="
                      + lateral.ToString("0.00") + " 水平距离=" + horizontal.ToString("0.00")
                      + "m 高于胸口=" + aboveChest.ToString("0.00") + "m");

            Assert.That(horizontal, Is.InRange(1.5f, 4.0f),
                "⑤相机水平距离应在 [1.5,4.0]m（实测 " + horizontal.ToString("0.00") + "m）");
            Assert.That(shoulderAngle, Is.InRange(15f, 45f),
                "⑤相机应在角色身后并横向偏出 15-45 度（实测 " + shoulderAngle.ToString("0.0") + " 度）");
            Assert.Greater(lateral, 0f, "⑤相机应在角色**右**后方（实测横向偏 " + lateral.ToString("0.00") + "，负数=左侧）");
            Assert.LessOrEqual(aboveChest, 1.0f,
                "⑤相机高于胸口不得超过 1.0m（实测 " + aboveChest.ToString("0.00") + "m）");
            Assert.LessOrEqual(aboveChest, 1.0f,
                "⑤相机高于胸口不得超过 1.0m（实测 " + aboveChest.ToString("0.00") + "m）");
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

        private static T FindStat<T>(System.Collections.Generic.IReadOnlyList<IModuleStats> stats) where T : class, IModuleStats
        {
            foreach (IModuleStats stat in stats) if (stat is T typed) return typed;
            Assert.Fail("缺少已知统计来源：" + typeof(T).Name);
            return null;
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

        [UnityEngine.TestTools.UnitySetUp]
        public System.Collections.IEnumerator RecordSceneOwnership()
        {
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
        public System.Collections.IEnumerator ActualBootKeyboardPointerAndModalGateReachProductionSideEffects()
        {
            var adsObserver = new AdsReadOnlyObserver();
            const string bootPath = "Assets/Scenes/Boot.unity";
            var keyboard = UnityEngine.InputSystem.InputSystem.AddDevice<UnityEngine.InputSystem.Keyboard>();
            var mouse = UnityEngine.InputSystem.InputSystem.AddDevice<UnityEngine.InputSystem.Mouse>();
            GameEntry game = null;
            try
            {
                adsObserver.Attach(keyboard, mouse);
                bool bootAbsent = !UnityEngine.SceneManagement.SceneManager.GetSceneByPath(bootPath).isLoaded;
                Assert.IsTrue(bootAbsent, "Requires isolated Boot ownership; existing scene is preserved");
                Assert.IsNull(UnityEngine.Object.FindFirstObjectByType<GameEntry>(), "Existing application is preserved");
                _ownsBoot = true;
                yield return UnityEngine.SceneManagement.SceneManager.LoadSceneAsync("Boot", UnityEngine.SceneManagement.LoadSceneMode.Additive);
                var config = UnityEngine.Object.FindAnyObjectByType<global::LiteGame.Battle.Dev.Session.DevStartupConfig>();
                Assert.IsNotNull(config);
                config.DirectToTraining = true;
                config.AutoHeadshot = false;
                config.BotFrozen = true;
                float deadline = UnityEngine.Time.realtimeSinceStartup + 100f;
                LiteGame.App.Composition.CompositionRoot root = null;
                while (UnityEngine.Time.realtimeSinceStartup < deadline)
                {
                    game = UnityEngine.Object.FindFirstObjectByType<GameEntry>();
                    if (game != null && game.Entry is ClientEntry entry) root = entry.Composition;
                    adsObserver.Bind(root);
                    if (root != null && root.Procedures.Current == ProcedureId.Battle
                        && root.BattleViews.LastCreated is global::LiteGame.Battle.View.Assembly.BattleViewRig built
                        && built.IsBuilt && built.View.View.LocalEntityId != 0) break;
                    yield return null;
                }
                Assert.IsNotNull(root);
                Assert.AreEqual(ProcedureId.Battle, root.Procedures.Current);
                var rig = root.BattleViews.LastCreated as global::LiteGame.Battle.View.Assembly.BattleViewRig;
                Assert.IsNotNull(rig); Assert.IsTrue(rig.IsBuilt);
                Assert.IsInstanceOf<LiteGame.Battle.Input.NewInputIntentSource>(root.Input.Source);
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
                var before = rig.View.View.LocalDisplayPosition;
                UnityEngine.InputSystem.InputSystem.QueueStateEvent(keyboard,
                    new UnityEngine.InputSystem.LowLevel.KeyboardState(UnityEngine.InputSystem.Key.W));
                yield return new UnityEngine.WaitForSecondsRealtime(0.6f);
                Assert.Greater(UnityEngine.Vector3.Distance(before, rig.View.View.LocalDisplayPosition), 0.15f,
                    "Actual keyboard must move actual local view through production sampling/prediction");
                Assert.Greater(UnityEngine.Vector3.Distance(cameraBeforeMove, playerCamera.Follow.position), 0.15f,
                    "Camera follow target must advance with actual keyboard movement through rendered frames");
                Assert.Less(UnityEngine.Vector3.Distance(root.Camera.Focus, rig.View.View.LocalDisplayPosition), 0.2f,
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
                var settingsPage = FindLiveButton("Btn_Close").GetComponentInParent<global::LiteGame.Settings.Presentation.Page_SettingsLogic>();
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
                before = rig.View.View.LocalDisplayPosition;
                UnityEngine.InputSystem.InputSystem.QueueStateEvent(keyboard,
                    new UnityEngine.InputSystem.LowLevel.KeyboardState(UnityEngine.InputSystem.Key.W));
                yield return new UnityEngine.WaitForSecondsRealtime(0.4f);
                UnityEngine.InputSystem.InputSystem.QueueStateEvent(keyboard, new UnityEngine.InputSystem.LowLevel.KeyboardState());
                Assert.Greater(UnityEngine.Vector3.Distance(before, rig.View.View.LocalDisplayPosition), 0.1f);
                UnityEngine.ScreenCapture.CaptureScreenshot(System.IO.Path.Combine(EvidenceDirectory, "actual-input-battle.png"));
                yield return null;
                adsObserver.Complete();
            }
            finally
            {
                try
                {
                    adsObserver.Finish(EvidenceDirectory);
                }
                finally
                {
                UnityEngine.InputSystem.InputSystem.RemoveDevice(mouse);
                UnityEngine.InputSystem.InputSystem.RemoveDevice(keyboard);
                }
            }
        }

        // Observation only; action candidates have no proven ownership link to Input.Source.
        private sealed class AdsReadOnlyObserver
        {
            private const int MaxSamples = 2048;
            private const int MaxTraceCharacters = 4 * 1024 * 1024;
            private const int MaxSnapshotCharacters = 64 * 1024;
            private const int MaxMilestones = 32;
            private const int MaxMilestoneCharacters = 512 * 1024;
            private const int MaxIdentities = 32;
            private const int MaxObservationErrorCharacters = 1024;
            private const string EvidenceSchema = "input-ads-readonly-v1";
            private const string EvidenceFile = "actual-input-ads-readonly.json";
            private readonly System.Collections.Generic.Queue<string> _trace = new System.Collections.Generic.Queue<string>();
            private readonly System.Collections.Generic.List<string> _milestones = new System.Collections.Generic.List<string>();
            private readonly System.Collections.Generic.List<object> _identities = new System.Collections.Generic.List<object>();
            private readonly System.Collections.Generic.List<UnityEngine.InputSystem.InputAction> _actions = new System.Collections.Generic.List<UnityEngine.InputSystem.InputAction>();
            private CompositionRoot _root;
            private UnityEngine.InputSystem.Keyboard _keyboard;
            private UnityEngine.InputSystem.Mouse _mouse;
            private string _stage = "devices-created";
            private string _firstFailure;
            private string _lastObservationError;
            private string _firstObservationError;
            private int _characters, _milestoneCharacters, _peakCharacters, _dropped, _milestoneDrops;
            private int _sequence, _callbacks, _observationErrors, _identityDrops, _attachCount, _detachCount;
            private int _inputUpdates, _beforeRenders, _preCulls, _srpFrames, _nonFiniteJsonNumbers;
            private long _captureTotalTicks, _captureMaxTicks;
            private bool _active, _afterInputAttached, _beforeRenderAttached, _preCullAttached, _srpAttached;
            private bool _completed, _finished;

            internal void Attach(UnityEngine.InputSystem.Keyboard keyboard, UnityEngine.InputSystem.Mouse mouse)
            {
                _keyboard = keyboard; _mouse = mouse;
                _active = true;
                _attachCount++;
                try
                {
                    UnityEngine.InputSystem.InputSystem.onAfterUpdate += AfterInput;
                    _afterInputAttached = true;
                    UnityEngine.Application.onBeforeRender += BeforeRender;
                    _beforeRenderAttached = true;
                    UnityEngine.Camera.onPreCull += PreCull;
                    _preCullAttached = true;
                    UnityEngine.Rendering.RenderPipelineManager.beginFrameRendering += BeginFrameRendering;
                    _srpAttached = true;
                    Mark("devices-created");
                }
                catch
                {
                    Detach();
                    throw;
                }
            }

            internal void Bind(CompositionRoot root) => _root = root;
            internal void Complete() { _completed = true; Mark("test-body-completed"); }
            internal void Mark(string stage)
            {
                _stage = stage;
                string sample = Capture("test-marker");
                if (sample == null) return;
                if (_milestones.Count < MaxMilestones && _milestoneCharacters + sample.Length <= MaxMilestoneCharacters)
                {
                    _milestones.Add(sample); _milestoneCharacters += sample.Length;
                }
                else _milestoneDrops++;
            }

            internal void Check(string stage, bool satisfied)
            {
                Mark(stage);
                if (!satisfied && _firstFailure == null)
                    _firstFailure = Capture("first-unsatisfied-original-assertion")
                        ?? Json(Object("frame", Time.frameCount, "stage", _stage, "sampleUnavailable", true));
            }

            private void AfterInput() { _inputUpdates++; Observe("input.onAfterUpdate"); }
            private void BeforeRender() { _beforeRenders++; Observe("application.onBeforeRender"); }
            private void PreCull(UnityEngine.Camera camera) { _preCulls++; Observe("camera.onPreCull"); }
            private void BeginFrameRendering(UnityEngine.Rendering.ScriptableRenderContext context, UnityEngine.Camera[] cameras)
            { _srpFrames++; Observe("srp.beginFrameRendering"); }
            private void Observe(string phase)
            {
                if (!_active) return;
                _callbacks++;
                Capture(phase);
            }

            private string Capture(string phase)
            {
                long started = System.Diagnostics.Stopwatch.GetTimestamp();
                try
                {
                    var row = Object("sequence", ++_sequence, "frame", Time.frameCount, "time", Time.timeAsDouble,
                        "realtime", Time.realtimeSinceStartupAsDouble, "phase", phase, "stage", _stage,
                        "renderedFrame", Time.renderedFrameCount, "deltaTime", Time.deltaTime, "unscaledDeltaTime", Time.unscaledDeltaTime,
                        "fixedTime", Time.fixedTimeAsDouble, "fixedDeltaTime", Time.fixedDeltaTime, "inFixedTimeStep", Time.inFixedTimeStep,
                        "inputUpdateOrdinal", _inputUpdates, "beforeRenderOrdinal", _beforeRenders,
                        "preCullOrdinal", _preCulls, "srpFrameOrdinal", _srpFrames,
                        "inputUpdateType", UnityEngine.InputSystem.LowLevel.InputState.currentUpdateType.ToString(),
                        "observerActive", _active, "testMouseId", _mouse?.deviceId, "testKeyboardId", _keyboard?.deviceId,
                        "rootIdentity", Identity(_root));
                    var mice = new System.Collections.Generic.List<object>();
                    foreach (var mouse in System.Linq.Enumerable.OfType<UnityEngine.InputSystem.Mouse>(UnityEngine.InputSystem.InputSystem.devices))
                        mice.Add(Object("id", mouse.deviceId, "name", mouse.name, "layout", mouse.layout,
                            "native", mouse.native, "remote", mouse.remote, "added", mouse.added,
                            "enabled", mouse.enabled, "current", ReferenceEquals(mouse, UnityEngine.InputSystem.Mouse.current),
                            "testOwned", ReferenceEquals(mouse, _mouse), "rightValue", mouse.rightButton.ReadValue(),
                            "rightPressed", mouse.rightButton.isPressed));
                    row["mice"] = mice;
                    row["aimActionOwnership"] = "Enabled Aim candidates only; no public Input.Source-to-action/asset identity link; ownership unproven even with one candidate.";
                    _actions.Clear();
                    UnityEngine.InputSystem.InputSystem.ListEnabledActions(_actions);
                    var aims = new System.Collections.Generic.List<object>();
                    foreach (var action in _actions)
                    {
                        if (!string.Equals(action.name, "Aim", StringComparison.Ordinal)) continue;
                        var map = action.actionMap;
                        var asset = map?.asset;
                        var controls = new System.Collections.Generic.List<object>();
                        foreach (var control in action.controls) controls.Add(Control(control));
                        var bindings = new System.Collections.Generic.List<object>();
                        foreach (var binding in action.bindings)
                            bindings.Add(Object("id", binding.id.ToString(), "path", binding.path,
                                "effectivePath", binding.effectivePath, "groups", binding.groups,
                                "action", binding.action, "isComposite", binding.isComposite,
                                "isPartOfComposite", binding.isPartOfComposite));
                        aims.Add(Object("identity", Identity(action), "id", action.id.ToString(), "name", action.name,
                            "assetInstanceId", asset == null ? (int?)null : asset.GetInstanceID(), "assetName", asset == null ? null : asset.name,
                            "mapId", map?.id.ToString(), "mapName", map?.name, "enabled", action.enabled,
                            "phase", action.phase.ToString(), "pressed", action.IsPressed(),
                            "activeControl", Control(action.activeControl), "controls", controls, "bindings", bindings));
                    }
                    row["enabledActionCount"] = _actions.Count;
                    row["enabledAimCandidates"] = aims;
                    row["enabledAimCandidateCount"] = aims.Count;
                    var input = _root?.Input;
                    var source = input?.Source;
                    row["inputIdentity"] = Identity(input);
                    row["source"] = Object("identity", Identity(source), "type", source?.GetType().FullName, "name", source?.Name);
                    if (input != null)
                    {
                        row["blocked"] = input.IsBlocked;
                        row["blockedBy"] = input.BlockedByName;
                        row["blockedReason"] = input.BlockedReason;
                        var pending = input.Pending;
                        row["pending"] = Object("entityId", pending.EntityId, "buttons", pending.Buttons,
                            "aim", (pending.Buttons & LiteSim.Input.SimInputFrame.ButtonAim) != 0u,
                            "moveX", pending.MoveX, "moveZ", pending.MoveZ,
                            "aimPointX", pending.AimPointX, "aimPointY", pending.AimPointY, "aimPointZ", pending.AimPointZ,
                            "actionSeq", pending.ActionSeq, "selectedWeaponSlot", pending.SelectedWeaponSlot,
                            "targetEntityId", pending.TargetEntityId);
                    }
                    var rig = _root?.BattleViews?.LastCreated as BattleViewRig;
                    var view = rig?.View?.View;
                    int slot = -1;
                    bool resolved = view != null && view.LocalEntityId != 0 && view.TryGetSlot(view.LocalEntityId, out slot);
                    row["localView"] = Object("rigIdentity", Identity(rig), "viewIdentity", Identity(view),
                        "built", rig != null && rig.IsBuilt, "entityId", view?.LocalEntityId, "slotResolved", resolved,
                        "slot", slot, "respawnSerial", view?.LocalRespawnSerial, "renderFrame", view?.RenderFrame,
                        "aiming", resolved && view.IsAiming(slot));
                    var cameras = new System.Collections.Generic.List<object>();
                    foreach (var camera in UnityEngine.Object.FindObjectsByType<Cinemachine.CinemachineVirtualCamera>(
                        UnityEngine.FindObjectsInactive.Include, UnityEngine.FindObjectsSortMode.None))
                        cameras.Add(Object("id", camera.GetInstanceID(), "name", camera.name,
                            "enabled", camera.enabled, "active", camera.gameObject.activeInHierarchy, "priority", camera.Priority));
                    row["virtualCameras"] = cameras;
                    string json = Json(row);
                    if (json.Length > MaxSnapshotCharacters) { _dropped++; return null; }
                    while (_trace.Count >= MaxSamples || _characters + json.Length > MaxTraceCharacters)
                    {
                        _characters -= _trace.Dequeue().Length; _dropped++;
                    }
                    _trace.Enqueue(json); _characters += json.Length;
                    _peakCharacters = Math.Max(_peakCharacters, _characters);
                    return json;
                }
                catch (Exception error)
                {
                    _observationErrors++;
                    string message = error.GetType().FullName + ": " + error.Message;
                    if (message.Length > MaxObservationErrorCharacters) message = message.Substring(0, MaxObservationErrorCharacters);
                    _lastObservationError = "frame=" + Time.frameCount + "; phase=" + phase + "; stage=" + _stage + "; " + message;
                    if (_firstObservationError == null) _firstObservationError = _lastObservationError;
                    return null;
                }
                finally
                {
                    long elapsed = System.Diagnostics.Stopwatch.GetTimestamp() - started;
                    _captureTotalTicks += elapsed;
                    _captureMaxTicks = Math.Max(_captureMaxTicks, elapsed);
                }
            }

            private int Identity(object value)
            {
                if (ReferenceEquals(value, null)) return 0;
                for (int i = 0; i < _identities.Count; i++) if (ReferenceEquals(_identities[i], value)) return i + 1;
                if (_identities.Count == MaxIdentities) { _identityDrops++; return -1; }
                _identities.Add(value); return _identities.Count;
            }

            private static object Control(UnityEngine.InputSystem.InputControl control)
                => control == null ? null : Object("path", control.path, "layout", control.layout,
                    "deviceId", control.device?.deviceId, "deviceName", control.device?.name);

            internal void Finish(string directory)
            {
                if (_finished) return;
                _finished = true;
                try
                {
                    Mark("test.finally.before-device-removal-and-teardown");
                    if (!_completed && _firstFailure == null)
                        _firstFailure = Capture("first-incomplete-test-finally")
                            ?? Json(Object("frame", Time.frameCount, "stage", _stage, "sampleUnavailable", true));
                }
                finally
                {
                    Detach();
                }
                var metadata = Object("schema", EvidenceSchema, "observerActive", _active, "completed", _completed,
                    "attachCount", _attachCount, "detachCount", _detachCount,
                    "detachProof", Object("afterInputSubscribed", _afterInputAttached, "beforeRenderSubscribed", _beforeRenderAttached,
                        "preCullSubscribed", _preCullAttached, "srpSubscribed", _srpAttached,
                        "detachedBeforeDeviceRemovalAndTearDown", !_active && _attachCount == _detachCount),
                    "callbacks", _callbacks, "sampleAttempts", _sequence, "retainedSamples", _trace.Count,
                    "captureTotalTicks", _captureTotalTicks, "captureMaxTicks", _captureMaxTicks,
                    "stopwatchFrequency", System.Diagnostics.Stopwatch.Frequency,
                    "captureTotalSeconds", (double)_captureTotalTicks / System.Diagnostics.Stopwatch.Frequency,
                    "captureMaxSeconds", (double)_captureMaxTicks / System.Diagnostics.Stopwatch.Frequency,
                    "droppedSamples", _dropped, "retainedCharacters", _characters, "peakTraceCharacters", _peakCharacters,
                    "maxSamples", MaxSamples, "maxTraceCharacters", MaxTraceCharacters, "maxSnapshotCharacters", MaxSnapshotCharacters,
                    "firstFailureContextCharacters", _firstFailure?.Length ?? 0,
                    "retainedUtf16PayloadBytes", 2L * (_characters + _milestoneCharacters + (_firstFailure?.Length ?? 0)),
                    "milestoneCount", _milestones.Count, "milestoneCharacters", _milestoneCharacters,
                    "milestoneDrops", _milestoneDrops, "maxMilestoneCharacters", MaxMilestoneCharacters,
                    "identityCount", _identities.Count, "identityDrops", _identityDrops,
                    "observationErrors", _observationErrors, "firstObservationError", _firstObservationError,
                    "lastObservationError", _lastObservationError, "nonFiniteNumberEncoding", "null",
                    "nonFiniteJsonNumberCount", _nonFiniteJsonNumbers,
                    "observationGranularity", "Public input Pending, SimView local facts/render snapshot frame and Unity clocks; no authoritative/sim execution frame is exposed by the observed ports.",
                    "diagnosticConclusion", "Observation only; a passing rerun does not establish an ADS fix.");
                string document = "{\"metadata\":" + Json(metadata) + ",\"firstFailureContext\":" + (_firstFailure ?? "null")
                    + ",\"milestones\":[" + string.Join(",", _milestones) + "],\"samples\":[" + string.Join(",", _trace) + "]}";
                System.IO.Directory.CreateDirectory(directory);
                System.IO.File.WriteAllText(System.IO.Path.Combine(directory, EvidenceFile), document, new System.Text.UTF8Encoding(false));
                _root = null; _keyboard = null; _mouse = null;
                _actions.Clear(); _identities.Clear(); _trace.Clear(); _milestones.Clear();
            }

            private void Detach()
            {
                if (!_active) return;
                if (_afterInputAttached) UnityEngine.InputSystem.InputSystem.onAfterUpdate -= AfterInput;
                _afterInputAttached = false;
                if (_beforeRenderAttached) UnityEngine.Application.onBeforeRender -= BeforeRender;
                _beforeRenderAttached = false;
                if (_preCullAttached) UnityEngine.Camera.onPreCull -= PreCull;
                _preCullAttached = false;
                if (_srpAttached) UnityEngine.Rendering.RenderPipelineManager.beginFrameRendering -= BeginFrameRendering;
                _srpAttached = false;
                _active = false;
                _detachCount++;
            }

            private static System.Collections.Generic.Dictionary<string, object> Object(params object[] pairs)
            {
                var result = new System.Collections.Generic.Dictionary<string, object>();
                for (int i = 0; i < pairs.Length; i += 2) result.Add((string)pairs[i], pairs[i + 1]);
                return result;
            }

            private string Json(object value)
            {
                if (value == null) return "null";
                if (value is string text)
                {
                    var escaped = new System.Text.StringBuilder("\"");
                    foreach (char character in text)
                    {
                        if (character == '\\' || character == '"') escaped.Append('\\').Append(character);
                        else if (character < ' ') escaped.Append("\\u").Append(((int)character).ToString("x4"));
                        else escaped.Append(character);
                    }
                    return escaped.Append('"').ToString();
                }
                if (value is bool boolean) return boolean ? "true" : "false";
                if (value is float single && (float.IsNaN(single) || float.IsInfinity(single))) { _nonFiniteJsonNumbers++; return "null"; }
                if (value is double number && (double.IsNaN(number) || double.IsInfinity(number))) { _nonFiniteJsonNumbers++; return "null"; }
                if (value is System.Collections.Generic.Dictionary<string, object> properties)
                {
                    var members = new System.Collections.Generic.List<string>();
                    foreach (var property in properties) members.Add(Json(property.Key) + ":" + Json(property.Value));
                    return "{" + string.Join(",", members) + "}";
                }
                if (value is System.Collections.Generic.List<object> values)
                {
                    var members = new System.Collections.Generic.List<string>();
                    foreach (var member in values) members.Add(Json(member));
                    return "[" + string.Join(",", members) + "]";
                }
                return ((IFormattable)value).ToString(null, System.Globalization.CultureInfo.InvariantCulture);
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

        private static System.Collections.IEnumerator ClickAfterRaycast(UnityEngine.UI.Button button,
            UnityEngine.InputSystem.Mouse mouse)
        {
            var pointer = AssertRaycast(button);
            Assert.IsInstanceOf<UnityEngine.InputSystem.UI.InputSystemUIInputModule>(
                UnityEngine.EventSystems.EventSystem.current.currentInputModule);
            var nativePointers = new System.Collections.Generic.List<UnityEngine.InputSystem.InputDevice>();
            foreach (var device in UnityEngine.InputSystem.InputSystem.devices)
            {
                if (!(device is UnityEngine.InputSystem.Pointer) || !device.native || !device.enabled) continue;
                nativePointers.Add(device);
                UnityEngine.InputSystem.InputSystem.DisableDevice(device);
            }
            try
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
            finally
            {
                foreach (var device in nativePointers)
                    if (device.added) UnityEngine.InputSystem.InputSystem.EnableDevice(device);
            }
        }

        [UnityEngine.TestTools.UnityTest]
        public System.Collections.IEnumerator DeviceEventsReachMigratedActionsAndIntentThenLifecycleReleasesAsset()
        {
            var keyboard = UnityEngine.InputSystem.InputSystem.AddDevice<UnityEngine.InputSystem.Keyboard>();
            var mouse = UnityEngine.InputSystem.InputSystem.AddDevice<UnityEngine.InputSystem.Mouse>();
            var actions = new LiteGame.Battle.Input.PlayerInputActions();
            var asset = actions.asset;
            var source = new LiteGame.Battle.Input.NewInputIntentSource(actions);
            var input = new LiteGame.Battle.Input.InputService();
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
                UnityEngine.InputSystem.InputSystem.RemoveDevice(mouse);
                UnityEngine.InputSystem.InputSystem.RemoveDevice(keyboard);
            }
        }
    }
}
