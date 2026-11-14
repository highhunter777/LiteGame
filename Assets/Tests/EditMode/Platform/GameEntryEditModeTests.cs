using System;
using System.Reflection;
using LiteFramework;
using LiteGame;
using LiteTesting.Unity;
using NUnit.Framework;
using UnityEngine;

namespace LiteGame.Tests.EditMode
{
    /// <summary>
    /// GameEntry 静态纪律用例（《商业级通用客户端框架总设计》§6.1 "使用 RuntimeInitializeOnLoadMethod(SubsystemRegistration) 清理静态兼容状态。）。
    /// </summary>
    public sealed class GameEntryEditModeTests : UnityTestBase
    {
        private static FieldInfo BootedField()
            => typeof(GameEntry).GetField("_booted", BindingFlags.NonPublic | BindingFlags.Static);



        [Test]
        public void Entry_真实宿主各状态_仅Running且根未取消时返回同实例()
        {
            var gameObject = new GameObject("B1dEntryLifecycle");
            var shell = gameObject.AddComponent<GameEntry>();
            var host = new ClientHost();
            var product = new ClientEntry();
            var root = new EntryGatedRoot();
            host.CompositionRoot(root);
            // 仅给被测壳写入已持有的实例，以控制异步生命周期；不反射读取或定位私有服务。
            typeof(GameEntry).GetField("_host", BindingFlags.Instance | BindingFlags.NonPublic).SetValue(shell, host);
            typeof(GameEntry).GetField("_entry", BindingFlags.Instance | BindingFlags.NonPublic).SetValue(shell, product);
            try
            {
                Assert.AreEqual(HostState.Created, host.State);
                Assert.IsNull(host.RootScope);
                Assert.IsNull(shell.Entry);
                var initialization = host.InitializeAsync();
                Assert.AreEqual(HostState.Initializing, host.State);
                Assert.IsNull(shell.Entry);
                root.BuildReady.TrySetResult();
                initialization.GetAwaiter().GetResult();
                Assert.AreEqual(HostState.Running, host.State);
                Assert.AreSame(product, shell.Entry);
                Assert.AreSame(shell.Entry, shell.Entry);
                host.RootScope.Cancel();
                Assert.AreEqual(HostState.Running, host.State);
                Assert.IsNull(shell.Entry, "取消根时即隐藏入口，不等待Closed");
                var shutdown = host.ShutdownAsync();
                Assert.AreEqual(HostState.ShuttingDown, host.State);
                Assert.IsNull(shell.Entry);
                root.ShutdownReady.TrySetResult();
                shutdown.GetAwaiter().GetResult();
                Assert.AreEqual(HostState.Closed, host.State);
                Assert.IsNull(shell.Entry);
            }
            finally
            {
                root.BuildReady.TrySetResult();
                root.ShutdownReady.TrySetResult();
                host.ForceReleaseRoot();
                UnityEngine.Object.DestroyImmediate(gameObject);
            }
        }

        private sealed class EntryGatedRoot : LiteFramework.Hosting.Abstractions.IClientCompositionRoot
        {
            public readonly Cysharp.Threading.Tasks.UniTaskCompletionSource BuildReady = new Cysharp.Threading.Tasks.UniTaskCompletionSource();
            public readonly Cysharp.Threading.Tasks.UniTaskCompletionSource ShutdownReady = new Cysharp.Threading.Tasks.UniTaskCompletionSource();
            public System.Collections.Generic.IReadOnlyList<string> Steps => Array.Empty<string>();
            public Cysharp.Threading.Tasks.UniTask BuildAsync(ClientScope rootScope, System.Threading.CancellationToken ct) => BuildReady.Task;
            public Cysharp.Threading.Tasks.UniTask WireAsync( System.Threading.CancellationToken ct) => Cysharp.Threading.Tasks.UniTask.CompletedTask;
            public Cysharp.Threading.Tasks.UniTask DisposeAsync(System.Threading.CancellationToken ct) => ShutdownReady.Task;
            public void Tick(float delta) { }
            public void ForceDispose() { }
        }
        [Test]
        public void 未配置入口_八个能力均为空_未启用探针不触碰依赖()
        {
            var entry = new ClientEntry();
            Assert.IsNull(entry.Content);
            Assert.IsNull(entry.Config);
            Assert.IsNull(entry.Scenes);
            Assert.IsNull(entry.Commands);
            Assert.IsNull(entry.Accounts);
            Assert.IsNull(entry.MetaLogin);
            Assert.IsNull(entry.Rooms);
            Assert.IsNull(entry.Procedures);
            Assert.IsFalse(InputModalProbe.TryArm(null, null));
            Assert.IsFalse(MemoryLoopProbe.TryArm(null, null));
            var host = new GameObject("B1dColdEntry");
            try { Assert.IsNull(host.AddComponent<GameEntry>().Entry); }
            finally { UnityEngine.Object.DestroyImmediate(host); }
        }
        [Test]
        public void 静态重置__booted跨Play残留被复位()
        {
            var field = BootedField();
            Assert.NotNull(field, "_booted 字段改名——同步更新本用例与 ResetForEditorReload");

            field.SetValue(null, true);                          // 模拟 Domain-Reload-Off 下上一场 Play 的残留
            GameEntry.ResetForEditorReload();                    // SubsystemRegistration 钩子在每次 Play 前调用

            Assert.False((bool)field.GetValue(null), "残留守卫未复位——第二次 Play 引导件会被误杀");
        }

        [Test]
        public void 静态重置_未引导态调用无副作用()
        {
            GameEntry.ResetForEditorReload();                    // 任何时候调用都安全（幂等清理）
            Assert.False((bool)BootedField().GetValue(null));
        }

        [Test]
        public void 入口类型名可解析且实现IClientEntry()
        {
            // B1.5 守卫：AOT 壳按程序集限定名反射装载；名字漂移 = 冷启动即“入口类型无法解析”。
            Type type = Type.GetType(ClientEntryLoader.EntryTypeName, throwOnError: false);
            Assert.NotNull(type, "入口类型无法解析：" + ClientEntryLoader.EntryTypeName);
            Assert.IsTrue(typeof(IClientEntry).IsAssignableFrom(type), "入口类型未实现 IClientEntry：" + type.FullName);
        }

        [Test]
        public void 冷启动错误面_固定标记与根件幂等()
        {
            Assert.AreEqual("[BootstrapError]", BootstrapErrorPresenter.SmokeMarker);
            try
            {
                BootstrapErrorPresenter.Show("guard smoke", ErrorKind.Fatal);
                Assert.NotNull(GameObject.Find(BootstrapErrorPresenter.ErrorUIRootName),
                    "冷启动错误面未创建最小错误 UI");

                BootstrapErrorPresenter.Show("guard smoke again", ErrorKind.Fatal);   // 幂等：Error 可重入
                Assert.NotNull(GameObject.Find(BootstrapErrorPresenter.ErrorUIRootName));
            }
            finally
            {
                var root = GameObject.Find(BootstrapErrorPresenter.ErrorUIRootName);
                if (root != null) UnityEngine.Object.DestroyImmediate(root);
            }
        }
    }
}


namespace LiteGame.Tests.EditMode
{
    public sealed class CompositionRootEditModeTests : LiteTesting.Unity.UnityTestBase
    {
        [TestCase(false, false)]
        [TestCase(true, false)]
        [TestCase(false, true)]
        public void ProductionRoot_LateThemeLeaseIsReleasedAndLaterUnitsAreNotConstructed(bool force, bool external)
        {
            var theme = UnityEngine.ScriptableObject.CreateInstance<LiteFramework.UI.UIThemeAsset>();
            var content = new GatedContent(theme);
            var root = CreateRoot(content);
            var host = new ClientHost().CompositionRoot(root);
            using var cts = new System.Threading.CancellationTokenSource();
            var pending = host.InitializeAsync(cts.Token);
            Assert.IsTrue(content.AcquireStarted, "真实根必须已运行到主题加载await边界");
            Assert.IsNull(root.UI);
            try
            {
                if (external) cts.Cancel();
                else if (force) host.ForceReleaseRoot();
                else host.ShutdownAsync().GetAwaiter().GetResult();
                content.Complete();
                Assert.Throws<OperationCanceledException>(() => pending.GetAwaiter().GetResult());
                Assert.IsTrue(content.Lease.IsReleased, "关闭后返回的租约必须就地归还");
                Assert.AreEqual(1, content.Releases);
                Assert.IsNull(root.UI, "取消后不得构造UIService");
                Assert.IsNull(root.Entities, "取消后不得继续构造战斗域");
                Assert.IsNull(root.MatchSessions, "取消后不得继续构造会话域");
                Assert.IsNull(root.Procedures, "取消后不得继续构造流程域");
                CollectionAssert.DoesNotContain(root.Steps, "Battle");
                Assert.IsEmpty(root.Stats);
                Assert.IsNull(host.AssemblyReport);
                Assert.AreEqual(HostState.Closed, host.State);
                Assert.IsTrue(host.RootScope.IsDisposed);
            }
            finally { content.Complete(); host.ForceReleaseRoot(); UnityEngine.Object.DestroyImmediate(theme); }
        }

        [Test]
        public void ProductionRoot_ThemeCancellationPropagatesWithoutFallback()
        {
            var theme = UnityEngine.ScriptableObject.CreateInstance<LiteFramework.UI.UIThemeAsset>();
            var content = new GatedContent(theme);
            var root = CreateRoot(content);
            var host = new ClientHost().CompositionRoot(root);
            var pending = host.InitializeAsync();
            var failure = new OperationCanceledException("theme canceled");
            content.Ready.TrySetException(failure);
            try
            {
                Assert.Throws<OperationCanceledException>(() => pending.GetAwaiter().GetResult());
                Assert.IsNull(root.UI);
                Assert.IsNull(root.Entities);
                Assert.AreEqual(HostState.Closed, host.State);
            }
            finally { host.ForceReleaseRoot(); UnityEngine.Object.DestroyImmediate(theme); }
        }

        [Test]
        public void ProductionRoot_StatsAreElevenOrderedUniqueReadOnlyInstancesAndOldViewClears()
        {
            var theme = UnityEngine.ScriptableObject.CreateInstance<LiteFramework.UI.UIThemeAsset>();
            var content = new GatedContent(theme);
            content.Complete();
            var root = CreateRoot(content);
            var host = new ClientHost().CompositionRoot(root);
            var cold = root.Stats;
            Assert.AreSame(cold, root.Stats);
            Assert.IsEmpty(cold);
            try
            {
                host.InitializeAsync().GetAwaiter().GetResult();
                var view = root.Stats;
                Assert.AreSame(view, root.Stats);
                Assert.AreEqual(11, view.Count);
                var expected = new LiteFramework.IModuleStats[]
                {
                    root.Infrastructure.Commands, (IModuleStats)root.Infrastructure.Dispatcher,
                    root.Events, root.WorldClock, root.UIClock,
                    view[5], root.UI, root.Entities, view[8], view[9], root.Procedures
                };
                CollectionAssert.AreEqual(new[] {"CommandBus","MainThreadDispatcher","EventBus","Clock.World","Clock.UI","TimelineRunner","UI","Entity","Audio","VFX","Procedure"},
                    System.Linq.Enumerable.ToArray(System.Linq.Enumerable.Select(view, s => s.StatsName)));
                for (int i = 0; i < expected.Length; i++)
                {
                    Assert.AreSame(expected[i], view[i]);
                    for (int j = i + 1; j < view.Count; j++) Assert.IsFalse(ReferenceEquals(view[i], view[j]));
                }
                Assert.IsInstanceOf<System.Collections.Generic.IList<IModuleStats>>(view);
                var cast = (System.Collections.Generic.IList<IModuleStats>)view;
                Assert.IsTrue(cast.IsReadOnly);
                Assert.Throws<NotSupportedException>(() => cast.Clear());
                host.RootScope.Cancel();
                Assert.IsEmpty(view, "已发出的旧视图在根取消时也必须清空");
                Assert.AreSame(cold, root.Stats);
                host.ShutdownAsync().GetAwaiter().GetResult();
                Assert.AreSame(cold, root.Stats);
                Assert.IsTrue(content.Lease.IsReleased);
                Assert.IsNull(root.UI);
                Assert.IsNull(root.Entities);
            }
            finally { host.ForceReleaseRoot(); UnityEngine.Object.DestroyImmediate(theme); }
        }

        [Test]
        public void ProductionRoot_DisposedAndCanceledStartRejectBeforeFactoriesAndWireRejectsClosedRoot()
        {
            var content = new GatedContent(null);
            var root = CreateRoot(content);
            root.ForceDispose();
            using var scope = new ClientScope("closed");
            Assert.Throws<ObjectDisposedException>(() => root.BuildAsync(scope, default));
            Assert.Throws<ObjectDisposedException>(() => root.WireAsync(default));
            Assert.IsFalse(content.AcquireStarted);
            var canceled = CreateRoot(content);
            using var canceledScope = new ClientScope("canceled");
            canceledScope.Cancel();
            Assert.Throws<OperationCanceledException>(() => canceled.BuildAsync(canceledScope, default).GetAwaiter().GetResult());
            Assert.IsEmpty(canceled.Steps);
            Assert.IsFalse(content.AcquireStarted);
        }

        [TestCase(false)]
        [TestCase(true)]
        public void ProductionRoot_ForceReleasesActualResourcesAndLateGracefulContinuationIsSafe(bool duringGraceful)
        {
            var theme = UnityEngine.ScriptableObject.CreateInstance<LiteFramework.UI.UIThemeAsset>();
            var content = new GatedContent(theme);
            content.Complete();
            var root = CreateRoot(content);
            var host = new ClientHost().CompositionRoot(root);
            try
            {
                host.InitializeAsync().GetAwaiter().GetResult();
                var view = root.Stats;
                var entities = root.Entities;
                var audio = (AudioService)view[8];
                var vfx = (VfxService)view[9];
                var ui = root.UI;
                var prefabs = root.PrefabLeases;
                content.ShutdownGate = duringGraceful ? new Cysharp.Threading.Tasks.UniTaskCompletionSource() : null;
                var closing = duringGraceful ? host.ShutdownAsync() : Cysharp.Threading.Tasks.UniTask.CompletedTask;
                if (duringGraceful) Assert.IsFalse(closing.GetAwaiter().IsCompleted);
                host.ForceReleaseRoot();
                var rejected = Assert.Throws<LiteFramework.UI.UIOpenException>(() => ui.ShowAsync(1));
                Assert.AreEqual(LiteFramework.UI.UIOpenFailure.Rejected, rejected.Reason);
                Assert.Throws<InvalidOperationException>(() => prefabs.GetAsync("closed-prefab").GetAwaiter().GetResult());
                Assert.IsTrue(entities.IsShutdown);
                Assert.IsTrue(audio.IsShutdown);
                Assert.IsTrue(vfx.IsShutdown);
                Assert.IsNull(root.UI);
                Assert.IsNull(root.Entities);
                Assert.IsNull(root.PrefabLeases);
                Assert.IsNull(root.Scenes);
                Assert.IsEmpty(view);
                Assert.IsTrue(content.Disposed);
                Assert.AreEqual(1, content.Input.Disposes);
                Assert.IsTrue(content.Lease.IsReleased);
                Assert.AreEqual(1, content.Releases);
                Assert.IsTrue(host.RootScope.IsDisposed);
                content.ShutdownGate?.TrySetResult();
                Assert.DoesNotThrow(() => closing.GetAwaiter().GetResult());
                host.ForceReleaseRoot();
                Assert.AreEqual(1, content.Input.Disposes);
                Assert.IsEmpty(host.ShutdownFailures);
                Assert.AreEqual(HostState.Closed, host.State);
            }
            finally { content.ShutdownGate?.TrySetResult(); host.ForceReleaseRoot(); UnityEngine.Object.DestroyImmediate(theme); }
        }

        internal sealed class DisposableInput : LiteGame.Modules.Input.IIntentSource, IDisposable
        {
            public int Disposes;
            public string Name => "B1e lifecycle input";
            public LiteGame.Modules.Input.IntentSample Sample(in LiteSim.SimVector3 localPos) => default;
            public void Dispose() => Disposes++;
        }

        internal static LiteGame.App.Composition.CompositionRoot CreateRoot(GatedContent content)
        {
            var app = new LiteGame.AppComposition();
            return new LiteGame.App.Composition.CompositionRoot(new LiteGame.Modules.Config.DeployBake(),
                _ => content,
                _ => app.SceneServiceFactory()(content.Inner),
                app.ConfigHealthProbeFactory(), app.CodeHealthProbeFactory(), app.ConfigServiceFactory(),
                _ => content.Input, app.CameraServiceFactory(), app.RoomBridgeFactory(), app.SimParams());
        }

        internal sealed class GatedContent : IContentService, IGenerationSink
        {
            public readonly Cysharp.Threading.Tasks.UniTaskCompletionSource<AssetLease<LiteFramework.UI.UIThemeAsset>> Ready = new Cysharp.Threading.Tasks.UniTaskCompletionSource<AssetLease<LiteFramework.UI.UIThemeAsset>>();
            public readonly YooAssetContentService Inner = new YooAssetContentService(new FileSystem(new UnityPathProvider(), new NewtonsoftJsonSerializer()));
            public readonly AssetLease<LiteFramework.UI.UIThemeAsset> Lease;
            public readonly DisposableInput Input = new DisposableInput();
            public Cysharp.Threading.Tasks.UniTaskCompletionSource ShutdownGate;
            public bool Disposed;
            public int Releases;
            public bool AcquireStarted;
            public GatedContent(LiteFramework.UI.UIThemeAsset theme) { Lease = new AssetLease<LiteFramework.UI.UIThemeAsset>("theme", theme, _ => Releases++); }
            public void Complete() => Ready.TrySetResult(Lease);
            public bool IsInitialized => Inner.IsInitialized;
            public Cysharp.Threading.Tasks.UniTask InitializeAsync(System.Threading.CancellationToken ct = default) => Inner.InitializeAsync(ct);
            public async Cysharp.Threading.Tasks.UniTask<AssetLease<T>> AcquireAsync<T>(string path, ContentGeneration generation = default, System.Threading.CancellationToken ct = default) where T : class
            {
                AcquireStarted = true;
                if (typeof(T) != typeof(LiteFramework.UI.UIThemeAsset)) return await Inner.AcquireAsync<T>(path, generation, ct);
                return (AssetLease<T>)(object)await Ready.Task;
            }
            public System.Collections.Generic.IReadOnlyList<string> ListAssetPathsByTag(string tag) => Inner.ListAssetPathsByTag(tag);
            public void Dispose() { Disposed = true; Inner.Dispose(); }
            public async Cysharp.Threading.Tasks.UniTask ShutdownAsync(System.Threading.CancellationToken ct = default)
            {
                if (ShutdownGate != null) await ShutdownGate.Task;
                Dispose();
            }
            public void Advise(ContentGeneration generation) => Inner.Advise(generation);
        }
    }
}
