using System;
using System.Collections.Generic;
using System.Threading;
using Cysharp.Threading.Tasks;
using LiteFramework;
using LiteGame;
using LiteTesting;
using LiteTesting.Unity;
using NUnit.Framework;
using UnityEngine;

using LiteFramework.Adapters.Newtonsoft;
using LiteFramework.Adapters.Unity;
using LiteFramework.Adapters.YooAsset;
using LiteFramework.Core.Clock;
using LiteFramework.Services.IO;
using LiteFramework.Core.Scope;
using LiteGame.HotFramework.Audio;


namespace LiteGame.Tests.EditMode
{
    /// <summary>
    /// 表现域生命周期收敛验收（《框架先行建设与业务接入专项设计》§6 样例三"场景与表现"的失败清单： **世界/UI 暂停、重复归还、加载后 Owner 已退出**；§5 接缝 1"谁创建、谁取消、谁等待清理。）。
    /// </summary>
    public sealed class PresentationLifecycleEditModeTests : UnityTestBase
    {
        // ---- ① Audio：分域时钟（世界暂停而 UI 正常）----

        /// <summary>可设定 ScaledDelta 的时钟替身。</summary>
        private sealed class FakeClock : IWorldClock, IUIClock
        {
            public float TimeScale { get; set; } = 1f;
            public bool Paused { get; set; }
            public float Now { get; private set; }
            public float ScaledDelta { get; set; }
            public void Tick(float realDelta) { Now += ScaledDelta; }
            public string StatsName => "FakeClock";
            public void Snapshot(Dictionary<string, string> into) => into.Clear();
        }

        [Test]
        public void 音频_绑定分域时钟后_StopAll与Shutdown仍幂等()
        {
            var world = new FakeClock { ScaledDelta = 1f / 60f };
            var ui = new FakeClock { ScaledDelta = 1f / 60f };
            var audio = new AudioService();
            audio.BindClocks(world, ui);

            var clip = AudioClip.Create("t", 4410, 1, 44100, false);
            try
            {
                audio.Play(AudioService.Group.Effect, clip);
                audio.Play(AudioService.Group.Bgm, clip);
                audio.StopAll();
                audio.Shutdown();
                audio.Shutdown();                       // 幂等

                Assert.Throws<ObjectDisposedException>(
                    () => audio.Play(AudioService.Group.Effect, clip), "关闭后拒绝播放（统一契约：抛 ObjectDisposedException）");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(clip);
            }
        }

        [Test]
        public void 音频_未绑定时钟_退化为真实帧步进不抛()
        {
            var audio = new AudioService();             // 未 BindClocks：编辑器/测试兜底路径
            var clip = AudioClip.Create("t", 4410, 1, 44100, false);
            try
            {
                audio.Play(AudioService.Group.Effect, clip, volume: 1f, fadeIn: 0.05f);   // 触发淡变路径
                Assert.DoesNotThrow(() => audio.Shutdown());
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(clip);
            }
        }

        // ---- ② Entity：实体作用域 + 关闭面 + 重复归还 ----

        /// <summary>即时加载口替身（可按 location 生产独立 prefab）。</summary>
        // ---- ③ Scene：迟到加载（§9"迟到结果释放自己的租约，不能回写已回收对象"）----

        [Test]
        public void 场景_释放后拒绝新加载()
        {
            var scene = NewSceneService();
            scene.ReleaseAll();

            Assert.IsTrue(scene.IsReleased);
            Assert.Throws<ObjectDisposedException>(
                () => scene.LoadSingleAsync("Assets/Scene/A.unity").GetAwaiter().GetResult(),
                "已释放的服务不得接受新加载");
            Assert.Throws<ObjectDisposedException>(
                () => scene.LoadAdditiveAsync("Assets/Scene/B.unity").GetAwaiter().GetResult());
        }

        [Test]
        public void 场景_释放幂等_且使在途加载过期()
        {
            var scene = NewSceneService();
            CancellationToken lifetime = scene.LifetimeToken;
            Assert.IsFalse(lifetime.IsCancellationRequested);

            scene.ReleaseAll();
            Assert.IsTrue(lifetime.IsCancellationRequested, "释放级联取消宿主代次令牌（在途加载的取消源）");

            Assert.DoesNotThrow(() => scene.ReleaseAll(), "幂等");
            Assert.AreEqual(0, scene.DiscardedLateLoads, "本次无在途加载——不应有迟到丢弃");
        }

        [Test]
        public void 场景_未加载时卸载为幂等noop()
        {
            var scene = NewSceneService();
            Assert.DoesNotThrow(() => scene.UnloadSingleAsync().GetAwaiter().GetResult());
            Assert.DoesNotThrow(() => scene.UnloadAdditiveAsync("Assets/Scene/X.unity").GetAwaiter().GetResult());
            Assert.IsNull(scene.SingleSceneName);
            Assert.AreEqual(0, scene.AdditiveCount);
        }

        private static SceneService NewSceneService()
            => new SceneService(new YooAssetContentService(
                new FileSystem(new UnityPathProvider(), new NewtonsoftJsonSerializer())));
    }
}
