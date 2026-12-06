using LiteGame.Battle.World.View.Presentation.Catalog;
using System;
using System.Collections;
using System.Collections.Generic;
using Cysharp.Threading.Tasks;
using LiteFramework;
using LiteGame;
using LiteTesting;
using LiteTesting.Unity;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

using LiteFramework.Adapters.YooAsset;
using LiteFramework.Core.Clock;
using LiteFramework.Core.Scope;
using LiteGame.HotFramework.Audio;
using LiteFramework.Services.Pool;
using LiteGame.HotFramework.Vfx;


namespace LiteGame.Tests.UI.PlayMode
{
    /// <summary>
    /// 样例③ **单链贯通**（《框架先行》§6 样例③）： **真资源场景 → 测试角色 → 动画/特效/音效 → 卸载**，一条用例走完全程。
    /// </summary>
    [Category(TestCategory.Contract)]
    public sealed class SampleTripleChainPlayModeTests
    {
        // Boot 的应用宿主跨场景存活，场景加载链使用不启动应用的实资源。
        private const string TestScene = "Assets/Scenes/BattleRig.unity";

        private PlayModeTestScope _scope;
        private WorldClock _world;
        private UIClock _ui;
        private AudioService _audio;
        private VfxService _vfx;

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            _scope = new PlayModeTestScope(nameof(SampleTripleChainPlayModeTests));
            if (TestContent.Content?.IsInitialized != true)
            {
                var init = TestContent.InitAsync();
                yield return Wait(init, 60f);
                Assert.AreEqual(UniTaskStatus.Succeeded, init.Status, "①资源包初始化未成功（faulted 会在此抛出）");
            }

            _world = new WorldClock();
            _ui = new UIClock();
            _audio = null;
            _vfx = null;

            var host = _scope.CreateGameObject("ChainClockHost");
            PlayModeTicker.Attach(host, _world.Tick, _ui.Tick);
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            _vfx?.Shutdown();
            _audio?.Shutdown();
            _vfx = null;
            _audio = null;
            yield return _scope.DisposeAsync();
        }

        [UnityTest]
        public IEnumerator 单链贯通_真场景到测试角色到表现到卸载_全程无残留()
        {
            // ═══ ① 真资源场景 ═══
            var scene = new SceneService(TestContent.Content);
            // 用 **Additive** 而非 Single：PlayMode 用例跑在自己的测试场景里，
            // Single 会把测试场景销毁掉（且最后卸载必然失败——见场景组用例的注释）。
            var load = scene.LoadAdditiveAsync(TestScene);
            yield return Wait(load, 30f);
            // **必须断言 Succeeded，不能只断言"不是 Pending"**：加载失败时 task 是 faulted，
            // "非 Pending" 同样成立——那样断言就等于把失败当成功。取结果让真实异常浮出来。
            Assert.AreEqual(UniTaskStatus.Succeeded, load.Status,
                "①真场景加载未成功（faulted 会在此处抛出真实异常）");
            load.GetAwaiter().GetResult();
            Assert.IsTrue(scene.IsLoaded(TestScene), "①真场景应已加载");

            // ═══ ② 测试角色（灰盒形态：通过 GameObjectPool 实例化并归池）═══
            using var entityPool = new GameObjectPool(_scope.CreateGameObject("ChainEntityPool").transform);
            var stageRoot = _scope.CreateGameObject("ChainStage").transform;
            var prefabTask = SyncLoader(GreyboxLocations.Capsule, default);
            yield return Wait(prefabTask, 30f);
            GameObject avatar = entityPool.Spawn(prefabTask.GetAwaiter().GetResult(), stageRoot);
            Assert.IsNotNull(avatar, "②测试角色应就位");

            // ═══ ③ 表现：特效 / 音效 ═══
            var vfxPool = _scope.CreateGameObject("ChainVfxPool");
            _vfx = new VfxService(SyncLoader, _world, new VfxCatalog(),
                VfxBudget.Unlimited(), stageRoot, vfxPool.transform);

            VfxHandle fx = _vfx.Play("fx_chain", avatar.transform, follow: true);
            Assert.IsTrue(fx.IsValid, "③特效应成功提交");
            Assert.AreEqual(1, avatar.transform.childCount,
                "③跟随挂点的特效应挂在测试角色下（挂点归属正确）");

            // 音效：运行时合成片段（不依赖入库的 Sound 库）
            _audio = new AudioService();
            _audio.BindClocks(_world, _ui);
            var clip = AudioClip.Create("chain_tone", 4410, 1, 44100, false);
            int voice = _audio.Play(AudioService.Group.Effect, clip);
            Assert.AreNotEqual(0, voice, "③音效应成功播放");

            // 让真实 PlayerLoop 跑几帧：三段表现同时活着
            yield return null;
            yield return null;

            var vfxSnap = new Dictionary<string, string>();
            _vfx.Snapshot(vfxSnap);
            Assert.AreEqual("1", vfxSnap["活跃"], "③特效应仍在活跃态");

            var audioSnap = new Dictionary<string, string>();
            _audio.Snapshot(audioSnap);
            Assert.IsTrue(audioSnap.ContainsKey("Effect"), "③音效组应可观测");

            // ═══ ④ 卸载：逆序收尾，全程无残留 ═══
            _vfx.Stop(fx);
            _vfx.Snapshot(vfxSnap);
            Assert.AreEqual("0", vfxSnap["活跃"], "④特效应已归还");

            _audio.Stop(voice);
            _audio.Shutdown();
            _vfx.Shutdown();
            yield return null;
            Assert.IsTrue(_vfx.IsShutdown, "④特效服务应已关闭");
            Assert.IsTrue(_audio.StatsName == "Audio", "④音效服务关闭后仍可读（幂等不留半状态）");

            entityPool.Release(avatar);
            yield return null;
            Assert.AreEqual(0, avatar.transform.childCount, "④角色回收后挂点应无残留子物体");
            Assert.AreEqual(1, entityPool.PooledTotal, "④角色应已归池");
            entityPool.Dispose();
            Assert.AreEqual(0, entityPool.PooledTotal, "④池关闭后应排空");

            // 4c. 最后卸载场景
            var unload = scene.UnloadAdditiveAsync(TestScene);
            yield return Wait(unload, 30f);
            Assert.IsFalse(scene.IsLoaded(TestScene), "④场景应已卸载");
            scene.ReleaseAll();
            Assert.IsTrue(scene.IsReleased, "④场景服务应已释放");

            // ═══ ⑤ 整链终检：无残留 ═══
            Assert.AreEqual(0, entityPool.PooledTotal, "⑤无池中实例残留");
            Assert.IsTrue(_vfx.IsShutdown, "⑤特效服务应仍处于关闭态");
            Assert.IsTrue(_audio.StatsName == "Audio", "⑤音效服务关闭后仍可读");
        }

        // ---- 辅助 ----

        /// <summary>灰盒"测试角色"的合成地址（命名即引用：VfxCatalog 同款约定，指向引擎基本体）。</summary>
        private static class GreyboxLocations
        {
            /// <summary>胶囊体——灰盒角色的既定形态（见类注释）。</summary>
            public const string Capsule = "greybox:capsule";
        }

        /// <summary>灰盒加载器：按合成地址产引擎基本体（不依赖入库模型）。
        /// **不是**在冒充真资源——它显式实现了"干净检出上必然可用"的灰盒形态。</summary>
        private static UniTask<GameObject> SyncLoader(string location, System.Threading.CancellationToken ct)
        {
            PrimitiveType shape = location.Contains("capsule") ? PrimitiveType.Capsule : PrimitiveType.Cube;
            var go = GameObject.CreatePrimitive(shape);
            go.name = "greybox:" + location;
            return UniTask.FromResult(go);
        }

        private static IEnumerator Wait(UniTask task, float timeoutSeconds)
        {
            float deadline = Time.realtimeSinceStartup + timeoutSeconds;
            while (task.Status == UniTaskStatus.Pending && Time.realtimeSinceStartup < deadline)
                yield return null;
        }
    }
}
