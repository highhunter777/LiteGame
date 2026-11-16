using LiteSim.Determinism;
using System;
using System.Reflection;
using LiteFramework;
using LiteGame;
using LiteTesting.Unity;
using NUnit.Framework;
using UnityEngine;
using LiteGame.App;
using LiteGame.App.Probes;
using LiteGame.Bootstrap;
using LiteFramework.Adapters.Newtonsoft;
using LiteFramework.Adapters.Unity.IO;
using LiteFramework.Adapters.YooAsset;
using LiteFramework.Core.Diagnostics;
using LiteFramework.Core.Errors;
using LiteFramework.Core.IO;
using LiteFramework.Core.Logging;
using LiteFramework.Core.Scope;
using LiteFramework.Hosting.Lifecycle;
using LiteFramework.Services.Audio;
using LiteFramework.Services.Content.Loading;
using LiteFramework.Services.Content.Version;
using LiteFramework.Services.Settings;
using LiteFramework.Services.Vfx.Handle;



namespace LiteGame.Tests.EditMode
{
    /// <summary>
    /// GameEntry 静态纪律用例（《商业级通用客户端框架总设计》§6.1 "使用 RuntimeInitializeOnLoadMethod(SubsystemRegistration) 清理静态兼容状态。）。
    /// </summary>
    public sealed class GameEntryEditModeTests : UnityTestBase
    {
        private ILog _previousLog;

        [SetUp]
        public void IsolateLogFacade()
        {
            _previousLog = Log.Current;
            Log.ResetForTesting();
        }

        [TearDown]
        public void RestoreLogFacade() => Log.Install(_previousLog);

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

        private sealed class EntryGatedRoot : global::LiteFramework.Hosting.Lifecycle.IClientCompositionRoot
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
                Assert.AreEqual(2, Log.ErrorCount);
                Assert.IsTrue(System.Linq.Enumerable.Any(Log.Recent, entry => entry.Message.Contains("guard smoke again")));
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
            var theme = UnityEngine.ScriptableObject.CreateInstance<global::LiteFramework.Services.UI.Style.Theme.UIThemeAsset>();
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
            var theme = UnityEngine.ScriptableObject.CreateInstance<global::LiteFramework.Services.UI.Style.Theme.UIThemeAsset>();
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
            var theme = UnityEngine.ScriptableObject.CreateInstance<global::LiteFramework.Services.UI.Style.Theme.UIThemeAsset>();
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
                var expected = new global::LiteFramework.Core.Diagnostics.IModuleStats[]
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
            var theme = UnityEngine.ScriptableObject.CreateInstance<global::LiteFramework.Services.UI.Style.Theme.UIThemeAsset>();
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
                var rejected = Assert.Throws<global::LiteFramework.Services.UI.Service.UIOpenException>(() => ui.ShowAsync(1));
                Assert.AreEqual(global::LiteFramework.Services.UI.Service.UIOpenFailure.Rejected, rejected.Reason);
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

        [TestCase(false)]
        [TestCase(true)]
        [Category("Contract")]
        public void ProductionRoot_SettingsPersistOnGracefulAndForcedShutdown(bool graceful)
        {
            const string file = "settings.json";
            const string key = "shutdown-regression-value";
            var files = new FileSystem(new UnityPathProvider(), new NewtonsoftJsonSerializer());
            var original = files.Exists(file) ? files.ReadAllBytes(file) : null;
            var theme = UnityEngine.ScriptableObject.CreateInstance<global::LiteFramework.Services.UI.Style.Theme.UIThemeAsset>();
            var content = new GatedContent(theme);
            content.Complete();
            var root = CreateRoot(content);
            var host = new ClientHost().CompositionRoot(root);
            try
            {
                host.InitializeAsync().GetAwaiter().GetResult();
                root.Settings.SetString(key, "persisted");
                if (graceful) host.ShutdownAsync().GetAwaiter().GetResult();
                host.ForceReleaseRoot();
                var fresh = new SettingService(files);
                fresh.Load();
                Assert.AreEqual("persisted", fresh.GetString(key));
                Assert.IsEmpty(host.ShutdownFailures);
            }
            finally
            {
                host.ForceReleaseRoot();
                UnityEngine.Object.DestroyImmediate(theme);
                if (original == null) files.Delete(file);
                else files.WriteAllBytes(file, original);
            }
        }

        internal sealed class DisposableInput : LiteGame.Battle.Input.IIntentSource, IDisposable
        {
            public int Disposes;
            public string Name => "B1e lifecycle input";
            public LiteGame.Battle.Input.IntentSample Sample(in LiteSim.Determinism.SimVector3 localPos) => default;
            public void Dispose() => Disposes++;
        }

        internal static LiteGame.App.Composition.CompositionRoot CreateRoot(GatedContent content)
        {
            var app = new global::LiteGame.App.AppComposition();
            return new LiteGame.App.Composition.CompositionRoot(new global::LiteGame.App.Content.Config.DeployBake(),
                _ => content,
                _ => app.SceneServiceFactory()(content.Inner),
                app.ConfigHealthProbeFactory(), app.CodeHealthProbeFactory(), app.ConfigServiceFactory(),
                _ => content.Input, app.CameraServiceFactory(), app.RoomBridgeFactory(), app.SimParams());
        }

        internal sealed class GatedContent : IContentService, IGenerationSink, global::LiteFramework.Services.Content.Activation.IContentCandidateRuntime
        {
            public readonly Cysharp.Threading.Tasks.UniTaskCompletionSource<AssetLease<global::LiteFramework.Services.UI.Style.Theme.UIThemeAsset>> Ready = new Cysharp.Threading.Tasks.UniTaskCompletionSource<AssetLease<global::LiteFramework.Services.UI.Style.Theme.UIThemeAsset>>();
            public readonly YooAssetContentService Inner = new YooAssetContentService(new FileSystem(new UnityPathProvider(), new NewtonsoftJsonSerializer()));
            public readonly AssetLease<global::LiteFramework.Services.UI.Style.Theme.UIThemeAsset> Lease;
            public readonly DisposableInput Input = new DisposableInput();
            public Cysharp.Threading.Tasks.UniTaskCompletionSource ShutdownGate;
            public bool Disposed;
            public int Releases;
            public bool AcquireStarted;
            public GatedContent(global::LiteFramework.Services.UI.Style.Theme.UIThemeAsset theme) { Lease = new AssetLease<global::LiteFramework.Services.UI.Style.Theme.UIThemeAsset>("theme", theme, _ => Releases++); }
            public void Complete() => Ready.TrySetResult(Lease);
            public Cysharp.Threading.Tasks.UniTask InitializeCandidateAsync(global::LiteFramework.Services.Content.Release.ReleaseManifest candidate, string candidateRoot, System.Threading.CancellationToken ct = default) => Inner.InitializeCandidateAsync(candidate, candidateRoot, ct);
            public bool IsInitialized => Inner.IsInitialized;
            public Cysharp.Threading.Tasks.UniTask InitializeAsync(System.Threading.CancellationToken ct = default) => Inner.InitializeAsync(ct);
            public async Cysharp.Threading.Tasks.UniTask<AssetLease<T>> AcquireAsync<T>(string path, ContentGeneration generation = default, System.Threading.CancellationToken ct = default) where T : class
            {
                AcquireStarted = true;
                if (typeof(T) != typeof(global::LiteFramework.Services.UI.Style.Theme.UIThemeAsset)) return await Inner.AcquireAsync<T>(path, generation, ct);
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

namespace LiteGame.Tests.EditMode
{
    public sealed class B2bAssemblyMergeEditModeTests : LiteTesting.Unity.UnityTestBase
    {
        private const string ProductAsmdef = "Assets/LiteGame/LiteGame.asmdef";
        private const string ProductGuid = "661521b3c52c40baaaf9edf018db96ca";
        private static readonly string[][] PreviousAssemblies =
        {
            new[] { "LiteGame.SimConfig", "cf5360533825a6d4780c3a173c72e1bb" },
            new[] { "LiteGame.MetaWire", "3fe2b4c069a8674469865e2db4af2f03" },
            new[] { "LiteGame.Adapters.Luban", "21251c9ac07f3284d81dfea07c7226b1" },
            new[] { "LiteGame.Adapters.Unity", "ca7a309564cf1ac4eb9e8523bb9d3a39" },
            new[] { "LiteGame.App", "661521b3c52c40baaaf9edf018db96ca" },
            new[] { "LiteGame.Core", "f60782f15ebb77c4aa75f9a47c58cf98" },
            new[] { "LiteGame.Battle.Abstractions", "6e36c84e1df784b489d3b82c39cd1f94" },
            new[] { "LiteGame.Modules.Battle", "328e5b545885b5c4bb4bb767378b3f5a" },
            new[] { "LiteGame.Modules.Camera", "1e4d505844ea7af48bbc14b57bf6da31" },
            new[] { "LiteGame.Modules.Composition", "e961b8877588b8a41b49ee2e37111cf2" },
            new[] { "LiteGame.Modules.Config", "27b8659cf571175469e61b2d9946491c" },
            new[] { "LiteGame.Modules.Dev", "3113589bf8f77404a9648e75d8ceb54b" },
            new[] { "LiteGame.Modules.Input", "f0eb6a3d6c0fbd142b8414106e3530d2" },
            new[] { "LiteGame.Modules.Map", "2462bf4beb4990446a17f2d989335bcd" },
            new[] { "LiteGame.Modules.Meta", "4050d7570c6809249abf86d4cb162961" },
            new[] { "LiteGame.Modules.Procedure", "de1204dbc4857344ea1bba85442bfe10" },
            new[] { "LiteGame.Modules.Session", "e9f38dd9f8d61274c842dcdaba83a8cc" },
            new[] { "LiteGame.Modules.Settings", "1979abc97a329dc4092422c6910ab625" },
            new[] { "LiteGame.Shared", "e923b6f9ee7f005448edd6973dce801e" },
            new[] { "LiteGame.Modules.UI", "b0fc9f04801c5974cbf1827ada603f29" },
        };

        [Serializable]
        private sealed class AssemblyDefinition
        {
            public string name;
            public string[] references;
            public string[] defineConstraints;
            public string[] includePlatforms;
        }

        private static AssemblyDefinition ReadDefinition(string path)
            => JsonUtility.FromJson<AssemblyDefinition>(System.IO.File.ReadAllText(path));

        [Test]
        public void ProductTypesAndEditorCompilationHaveOneRealAssemblyOwner()
        {
            Type[] types = { typeof(ClientEntry), typeof(LiteGame.App.Composition.CompositionRoot),
                typeof(global::LiteGame.Settings.ProductSettings), typeof(LiteGame.Battle.Map.MapBoundsMarker) };
            foreach (var type in types) Assert.AreEqual("LiteGame", type.Assembly.GetName().Name, type.FullName);
            var assemblies = UnityEditor.Compilation.CompilationPipeline.GetAssemblies();
            var product = System.Linq.Enumerable.Single(assemblies, a => a.name == "LiteGame");
            Assert.Greater(product.sourceFiles.Length, 100);
            foreach (var source in product.sourceFiles)
                Assert.IsTrue(System.Linq.Enumerable.Any(new[] { "Assets/LiteGame/", "Packages/com.litegame.shared/Runtime/Config/", "Packages/com.litegame.shared/Runtime/MetaWire/" }, root => source.Replace('\\', '/').StartsWith(root, StringComparison.Ordinal)), source);
            foreach (var assembly in assemblies)
            {
                foreach (var old in PreviousAssemblies) Assert.AreNotEqual(old[0], assembly.name);
                if (assembly.name == "LiteGame" || !assembly.name.StartsWith("LiteGame", StringComparison.Ordinal)) continue;
                if (assembly.name.StartsWith("LiteGame.Editor", StringComparison.Ordinal)
                    || assembly.name == "LiteGame.Bootstrap" || assembly.name == "LiteGame.Adapters.Dev"
                    || assembly.name.Contains("Tests")) continue;
                Assert.Fail("Unexpected product assembly owner: " + assembly.name);
            }
        }

        [Test]
        public void OldDefinitionsNamesAndRetiredGuidsAreAbsentFromAllAssemblyReferences()
        {
            Assert.AreEqual(ProductGuid, UnityEditor.AssetDatabase.AssetPathToGUID(ProductAsmdef));
            foreach (string root in new[] { "Assets", "Packages" })
            foreach (string path in System.IO.Directory.GetFiles(root, "*.asmdef", System.IO.SearchOption.AllDirectories))
            {
                var definition = ReadDefinition(path);
                foreach (var old in PreviousAssemblies)
                {
                    Assert.AreNotEqual(old[0], definition.name, path);
                    CollectionAssert.DoesNotContain(definition.references ?? Array.Empty<string>(), old[0], path);
                    if (old[1] != ProductGuid)
                        CollectionAssert.DoesNotContain(definition.references ?? Array.Empty<string>(), "GUID:" + old[1], path);
                }
            }
            foreach (var old in PreviousAssemblies)
            {
                if (old[1] == ProductGuid) continue;
                string deletedPath = UnityEditor.AssetDatabase.GUIDToAssetPath(old[1]);
                if (string.IsNullOrEmpty(deletedPath)) continue;
                Assert.IsFalse(System.IO.File.Exists(deletedPath), old[0]);
                Assert.IsNull(UnityEditor.AssetDatabase.LoadMainAssetAtPath(deletedPath), old[0]);
            }
        }

        [Test]
        public void BootstrapStaysAotDevStaysConditionalAndFriendsMatchRealConsumers()
        {
            Assert.AreEqual("LiteGame.Bootstrap", typeof(ClientEntryLoader).Assembly.GetName().Name);
            string[] hot = { "LiteGame", "LiteSim", "LiteSync", "LiteGame.SimConfig", "LiteGame.MetaWire" };
            foreach (var reference in typeof(ClientEntryLoader).Assembly.GetReferencedAssemblies())
                CollectionAssert.DoesNotContain(hot, reference.Name);
            var product = ReadDefinition(ProductAsmdef);
            CollectionAssert.DoesNotContain(product.references, "LiteGame.Adapters.Dev");
            foreach (var reference in product.references) Assert.IsFalse(reference.StartsWith("RoomServer.", StringComparison.Ordinal));
            var dev = ReadDefinition("Assets/LiteGame/Dev/LiteGame.Adapters.Dev.asmdef");
            CollectionAssert.AreEqual(new[] { "UNITY_EDITOR || DEVELOPMENT_BUILD || LITEFRAMEWORK_DEBUG" }, dev.defineConstraints);
            CollectionAssert.Contains(dev.references, "LiteGame");
            var friends = System.Linq.Enumerable.Select(typeof(ClientEntry).Assembly.GetCustomAttributes<System.Runtime.CompilerServices.InternalsVisibleToAttribute>(), a => a.AssemblyName);
            CollectionAssert.AreEquivalent(new[] { "LiteGame.Adapters.Dev", "LiteGame.EditModeTests", "LiteGame.Editor", "LiteGame.Editor.Core", "LiteGame.Editor.UITools", "LiteGame.UI.PlayModeTests" }, friends);
            Assert.IsFalse(typeof(LiteGame.App.Composition.CompositionRoot).IsPublic);
        }

        [Test]
        public void LoaderActuallyConstructsProductAndLinkXmlPreservesItsAssembly()
        {
            Assert.AreEqual(typeof(ClientEntry), Type.GetType(ClientEntryLoader.EntryTypeName, true));
            Assert.IsInstanceOf<ClientEntry>(ClientEntryLoader.Load());
            var xml = System.Xml.Linq.XDocument.Load("Assets/LiteGame/link.xml");
            var preserved = System.Linq.Enumerable.Single(xml.Root.Elements("assembly"), e => (string)e.Attribute("fullname") == "LiteGame");
            Assert.AreEqual("all", (string)preserved.Attribute("preserve"));
            foreach (var old in PreviousAssemblies)
                Assert.IsFalse(System.Linq.Enumerable.Any(xml.Root.Elements("assembly"), e => (string)e.Attribute("fullname") == old[0]));
        }

        [Test]
        public void HybridClrSourceAndLiveSettingsUseProductAssembliesWithoutEnablingIt()
        {
            var tool = typeof(global::LiteGame.Editor.HybridCLRTool);
            var expected = new[] { "LiteSim", "LiteSync", "LiteGame" };
            var source = (string[])tool.GetField("RequiredHotAssemblies", BindingFlags.NonPublic | BindingFlags.Static).GetValue(null);
            CollectionAssert.AreEqual(expected, source);
            var development = (string[])tool.GetField("DevelopmentHotAssemblies", BindingFlags.NonPublic | BindingFlags.Static).GetValue(null);
            CollectionAssert.AreEqual(new[] { "LiteGame.Adapters.Dev", "RoomServer.Runtime", "RoomServer.Application.Runtime" }, development);
            var settingsType = System.Linq.Enumerable.First(System.Linq.Enumerable.Select(AppDomain.CurrentDomain.GetAssemblies(), a => a.GetType("HybridCLR.Settings.HybridCLRSettings")), t => t != null);
            var settings = settingsType.GetProperty("instance", BindingFlags.Public | BindingFlags.Static | BindingFlags.FlattenHierarchy).GetValue(null);
            Assert.IsFalse((bool)settingsType.GetField("enable").GetValue(settings));
            CollectionAssert.AreEqual(expected, (string[])settingsType.GetField("hotUpdateAssemblies").GetValue(settings));
        }

        [Test]
        public void GeneratedTablesCompileIntoProductThroughAsmref()
        {
            Assert.IsFalse(System.IO.File.Exists("Assets/GameData/Generated/Luban.Tables.asmdef"));
            string reference = System.IO.File.ReadAllText("Assets/GameData/Generated/LiteGame.Tables.asmref");
            StringAssert.Contains("GUID:661521b3c52c40baaaf9edf018db96ca", reference);
            Assert.AreEqual("LiteGame", typeof(cfg.Tables).Assembly.GetName().Name);
        }

        [TestCase("Assets/LiteGame/Bootstrap/GameEntry.cs", typeof(GameEntry))]
        [TestCase("Assets/LiteGame/Battle/Map/MapBoundsMarker.cs", typeof(LiteGame.Battle.Map.MapBoundsMarker))]
        public void SerializedMonoScriptsStillResolveToTheirRealTypes(string path, Type expected)
        {
            var script = UnityEditor.AssetDatabase.LoadAssetAtPath<UnityEditor.MonoScript>(path);
            Assert.IsNotNull(script, path);
            Assert.AreEqual(expected, script.GetClass(), path);
        }

        [Test]
        public void TrainingBoundsSeedWritesDefaultsAndPreservesExistingMarker()
        {
            var root = new GameObject("B2bTransientMapBounds");
            try
            {
                var ensure = typeof(global::LiteGame.Editor.Baking.Targets.TrainingGroundLayout).GetMethod("EnsureBounds", BindingFlags.NonPublic | BindingFlags.Static);
                var output = new System.Text.StringBuilder();
                ensure.Invoke(null, new object[] { root.transform, output });
                var marker = root.GetComponentInChildren<LiteGame.Battle.Map.MapBoundsMarker>();
                Assert.IsNotNull(marker);
                Assert.AreEqual(0f, marker.GroundY);
                Assert.AreEqual(global::LiteGame.Editor.Baking.Targets.TrainingGroundLayout.SeedHalfExtent, marker.HalfWidth);
                Assert.AreEqual(global::LiteGame.Editor.Baking.Targets.TrainingGroundLayout.SeedHalfExtent, marker.HalfDepth);
                marker.GroundY = 3f; marker.HalfWidth = 17f; marker.HalfDepth = 29f;
                ensure.Invoke(null, new object[] { root.transform, output });
                Assert.AreEqual(1, root.GetComponentsInChildren<LiteGame.Battle.Map.MapBoundsMarker>().Length);
                Assert.AreEqual(3f, marker.GroundY); Assert.AreEqual(17f, marker.HalfWidth); Assert.AreEqual(29f, marker.HalfDepth);
            }
            finally { UnityEngine.Object.DestroyImmediate(root); }
        }
    }
}

namespace LiteGame.Tests.EditMode
{
    public sealed class B2cSharedAssemblyMergeEditModeTests : LiteTesting.Unity.UnityTestBase
    {
        private const string ProductReference = "GUID:661521b3c52c40baaaf9edf018db96ca";
        private const string SharedRuntime = "Packages/com.litegame.shared/Runtime/";

        [Serializable]
        private sealed class AssemblyReference { public string reference; }

        [Test]
        public void AllTwentyOneSharedSourcesHaveExactlyOneRealProductOwner()
        {
            var assemblies = UnityEditor.Compilation.CompilationPipeline.GetAssemblies();
            int total = 0;
            foreach (var segment in new[] { new { Name = "Config", Count = 4 }, new { Name = "MetaWire", Count = 17 } })
            {
                var paths = System.IO.Directory.GetFiles(SharedRuntime + segment.Name, "*.cs", System.IO.SearchOption.AllDirectories);
                Assert.AreEqual(segment.Count, paths.Length, segment.Name);
                foreach (var path in paths)
                {
                    string normalized = path.Replace('\\', '/');
                    var owners = System.Linq.Enumerable.Where(assemblies, a => System.Linq.Enumerable.Any(a.sourceFiles,
                        source => source.Replace('\\', '/') == normalized));
                    CollectionAssert.AreEqual(new[] { "LiteGame" }, System.Linq.Enumerable.ToArray(System.Linq.Enumerable.Select(owners, a => a.name)), normalized);
                    total++;
                }
            }
            Assert.AreEqual(21, total);
        }

        [Test]
        public void SharedRepresentativeTypesResolveFromLoadedProductAssembly()
        {
            Type[] types = { typeof(LiteGame.Modules.Config.BattleStrategyTableReader), typeof(LiteGame.Modules.Config.MapTableProjection),
                typeof(LiteGame.Modules.Config.SimConfigMapper), typeof(LiteGame.Modules.Config.TableLayout),
                typeof(MetaWire.JoinTicketInfo), typeof(MetaWire.MetaError) };
            foreach (var type in types) Assert.AreEqual("LiteGame", type.Assembly.GetName().Name, type.FullName);
        }

        [TestCase("Config/LiteGame.SimConfig", "548551226812e044e979e04157840bea", "cf5360533825a6d4780c3a173c72e1bb")]
        [TestCase("MetaWire/LiteGame.MetaWire", "c366ad8fe85608b4b803e1f56976689b", "3fe2b4c069a8674469865e2db4af2f03")]
        public void SharedAssemblyReferencesTargetRootAndRetireOldGuids(string relative, string currentGuid, string retiredGuid)
        {
            string path = SharedRuntime + relative;
            Assert.IsFalse(System.IO.File.Exists(path + ".asmdef"));
            Assert.IsFalse(System.IO.File.Exists(path + ".asmdef.meta"));
            var reference = JsonUtility.FromJson<AssemblyReference>(System.IO.File.ReadAllText(path + ".asmref"));
            Assert.AreEqual(ProductReference, reference.reference);
            Assert.AreEqual(currentGuid, UnityEditor.AssetDatabase.AssetPathToGUID(path + ".asmref"));
            string resolvedRetired = UnityEditor.AssetDatabase.GUIDToAssetPath(retiredGuid);
            Assert.IsTrue(string.IsNullOrEmpty(resolvedRetired) || !System.IO.File.Exists(resolvedRetired), retiredGuid);
            foreach (string root in new[] { "Assets", "Packages" })
            foreach (string extension in new[] { "*.asmdef", "*.asmref" })
            foreach (string asset in System.IO.Directory.GetFiles(root, extension, System.IO.SearchOption.AllDirectories))
                StringAssert.DoesNotContain(retiredGuid, System.IO.File.ReadAllText(asset), asset);
        }

        [Test]
        public void AllLoadedAotAssembliesHaveNoHotAssemblyReferences()
        {
            string[] aot = { "LiteFramework", "LiteNet", "LiteGame.Bootstrap" };
            string[] hot = { "LiteGame", "LiteSim", "LiteSync", "LiteGame.Adapters.Dev", "LiteGame.SimConfig", "LiteGame.MetaWire" };
            foreach (var name in aot)
            {
                var assembly = System.Linq.Enumerable.Single(AppDomain.CurrentDomain.GetAssemblies(), a => a.GetName().Name == name);
                foreach (var reference in assembly.GetReferencedAssemblies()) CollectionAssert.DoesNotContain(hot, reference.Name, name);
            }
        }
    }
}

namespace LiteGame.Tests.EditMode
{
    public sealed class B3aRetirementEditModeTests : LiteTesting.Unity.UnityTestBase
    {
        [TestCase("Packages/com.litegame.framework/Runtime/Core/DI/ServiceContainer.cs", "8ae4b80f177280c44bf7d4011708368c", "LiteFramework.ServiceContainer")]
        [TestCase("Packages/com.litegame.framework/Runtime/Core/DI/ServiceOwnership.cs", "f7ec276026d3ebc4ea107d5a6f9f5c32", "LiteFramework.ServiceOwnership")]
        [TestCase("Packages/com.litegame.framework/Runtime/Core/Module/FrameSchedule.cs", "bad373c76a00d864587002198ab8271b", "LiteFramework.FrameSchedule")]
        [TestCase("Assets/LiteGame/Modules/UI/Pages/IPageDirectory.cs", "b8e6db7d28bbce14fb567f65dde1158a", "LiteGame.Modules.UI.Pages.IPageDirectory")]
        [TestCase("Assets/LiteGame/Modules/Settings/Abstractions/ILookPreferences.cs", "ef2927dd23343cc479015ed7f87bdea9", "LiteGame.Modules.Settings.ILookPreferences")]
        public void RetiredTypeSourceMetaAndGuidAreAbsent(string path, string guid, string fullName)
        {
            Assert.IsFalse(System.IO.File.Exists(path), path);
            Assert.IsFalse(System.IO.File.Exists(path + ".meta"), path);
            Assert.IsNull(UnityEditor.AssetDatabase.LoadMainAssetAtPath(path), path);
            Assert.IsEmpty(UnityEditor.AssetDatabase.AssetPathToGUID(path, UnityEditor.AssetPathToGUIDOptions.OnlyExistingAssets), guid);
            string cachedPath = UnityEditor.AssetDatabase.GUIDToAssetPath(guid);
            Assert.IsTrue(string.IsNullOrEmpty(cachedPath) || !System.IO.File.Exists(cachedPath), guid);
            foreach (var assembly in AppDomain.CurrentDomain.GetAssemblies())
                Assert.IsNull(assembly.GetType(fullName, false), fullName + " in " + assembly.FullName);
        }

        [Test]
        public void ConcretePageDirectoryImplementsFrameworkCatalogAndForwardsExactDefinitions()
        {
            var directory = global::LiteGame.App.Pages.UIPageDirectory.Instance;
            global::LiteFramework.Services.UI.Form.IPageCatalog catalog = directory;
            Assert.AreNotEqual(typeof(global::LiteGame.App.Pages.UIPageDirectory).Assembly, typeof(global::LiteFramework.Services.UI.Form.IPageCatalog).Assembly);
            Assert.AreSame(global::LiteGame.App.Pages.Generated.UIPageCatalog.All, directory.All);
            Assert.AreEqual(global::LiteGame.App.Pages.Generated.UIPageCatalog.All.Length, directory.All.Count);
            foreach (var page in directory.All)
                Assert.AreSame(global::LiteGame.App.Pages.Generated.UIPageCatalog.Instance.Get(page.Id), catalog.Get(page.Id));
            Assert.AreEqual(typeof(global::LiteGame.App.Pages.UIPageDirectory),
                typeof(LiteGame.App.Composition.CompositionRoot).GetProperty("PageDirectory", BindingFlags.Instance | BindingFlags.NonPublic).PropertyType);
        }

        [Test]
        public void ConcreteLookPreferencesPreservesDefaultsCachedRefreshAndNullContract()
        {
            // No Load or Save: all reads and writes stay in the fresh settings dictionary.
            var store = new SettingService(new FileSystem(new UnityPathProvider(), new NewtonsoftJsonSerializer()));
            var settings = new global::LiteGame.Settings.GameSettings(store);
            var look = new global::LiteGame.Settings.LookPreferences(settings);
            Assert.AreEqual(global::LiteGame.Settings.ControlOptions.DefaultLookSensitivity, look.SensitivityMultiplier);
            Assert.AreEqual(global::LiteGame.Settings.ControlOptions.DefaultAdsSensitivity, look.AdsScaleMultiplier);
            Assert.IsFalse(look.InvertY);
            float old = look.SensitivityMultiplier;
            settings.LookSensitivity.Set(old * 2f);
            settings.AdsSensitivity.Set(0.5f);
            settings.InvertLookY.Set(true);
            Assert.AreEqual(old, look.SensitivityMultiplier, "读取缓存必须等显式刷新");
            Assert.IsFalse(look.InvertY);
            look.Refresh();
            Assert.AreEqual(settings.LookSensitivity.Get(), look.SensitivityMultiplier);
            Assert.AreEqual(settings.AdsSensitivity.Get(), look.AdsScaleMultiplier);
            Assert.IsTrue(look.InvertY);
            settings.ResetAll();
            look.Refresh();
            Assert.AreEqual(global::LiteGame.Settings.ControlOptions.DefaultLookSensitivity, look.SensitivityMultiplier);
            Assert.AreEqual(global::LiteGame.Settings.ControlOptions.DefaultAdsSensitivity, look.AdsScaleMultiplier);
            Assert.IsFalse(look.InvertY);
            Assert.Throws<ArgumentNullException>(() => new global::LiteGame.Settings.LookPreferences(null));
            Assert.AreEqual(typeof(global::LiteGame.Settings.LookPreferences), typeof(global::LiteGame.Settings.ProductSettings).GetProperty("Look").PropertyType);
        }

        [Test]
        public void LanguageSetting_PersistsAcrossFreshStore_NormalizesInvalidAndNull_AndResetPersistsDefault()
        {
            string directory = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "litegame-language-" + Guid.NewGuid().ToString("N"));
            var files = new FileSystem(new LanguageTestPaths(directory), new NewtonsoftJsonSerializer());
            try
            {
                var store = new SettingService(files);
                var settings = new global::LiteGame.Settings.GameSettings(store);
                Assert.AreEqual("zh-CN", settings.Language.Get());
                settings.Language.Set("en"); store.SaveIfDirty();
                var restarted = new SettingService(files); restarted.Load();
                var fresh = new global::LiteGame.Settings.GameSettings(restarted);
                Assert.AreEqual("en", fresh.Language.Get());
                restarted.SetString("lang", "invalid");
                Assert.AreEqual("zh-CN", fresh.Language.Get());
                fresh.Language.Set(null);
                Assert.AreEqual("zh-CN", fresh.Language.Get());
                fresh.Language.Set("en"); fresh.ResetAll(); restarted.SaveIfDirty();
                var resetStore = new SettingService(files); resetStore.Load();
                Assert.AreEqual("zh-CN", new global::LiteGame.Settings.GameSettings(resetStore).Language.Get());
                Assert.AreEqual("zh-CN", global::LiteGame.Settings.LanguageOptions.CodeAt(-1));
                Assert.AreEqual("zh-CN", global::LiteGame.Settings.LanguageOptions.CodeAt(int.MaxValue));
            }
            finally { if (System.IO.Directory.Exists(directory)) System.IO.Directory.Delete(directory, true); }
        }

        private sealed class LanguageTestPaths : LiteFramework.Core.IO.IPathProvider
        {
            public LanguageTestPaths(string directory) => RootPath = directory;
            public string RootPath { get; }
        }
    }
}

namespace LiteGame.Tests.EditMode
{
    public sealed class B3bSettingsDirectoryEditModeTests : LiteTesting.Unity.UnityTestBase
    {
        private static readonly string[][] SettingsSources =
        {
            new[] { "Assets/LiteGame/Settings/ISettingsPagePort.cs", "fb83f74ac1d696c45b0ca2fa0c5f546d", "LiteGame.Settings.ISettingsPagePort" },
            new[] { "Assets/LiteGame/Settings/AudioSettingsApplier.cs", "24e0a00e16ca1ed40ba40dd11a8d59b9", "LiteGame.Settings.AudioSettingsApplier" },
            new[] { "Assets/LiteGame/Settings/DisplaySettingsApplier.cs", "a09b1271d2dcad54e9202b3884110e67", "LiteGame.Settings.DisplaySettingsApplier" },
            new[] { "Assets/LiteGame/Settings/GraphicsSettingsApplier.cs", "37d368548c6d77b4e928ccfcbe052d75", "LiteGame.Settings.GraphicsSettingsApplier" },
            new[] { "Assets/LiteGame/Settings/LookPreferences.cs", "20e34d68f3f06ac46b0f5613668d8d53", "LiteGame.Settings.LookPreferences" },
            new[] { "Assets/LiteGame/Settings/GameSettings.cs", "b8d373283359bdf45a1171f5775d69a3", "LiteGame.Settings.GameSettings" },
            new[] { "Assets/LiteGame/Settings/ProductSettings.cs", "ba7f1921fb7644bca20aa2da21578505", "LiteGame.Settings.ProductSettings" },
            new[] { "Assets/LiteGame/Settings/ControlOptions.cs", "8073a30db31b4e64a845a8064ccecb74", "LiteGame.Settings.ControlOptions" },
            new[] { "Assets/LiteGame/Settings/DisplayOptions.cs", "7108a20b832c8ba4a9e6e42064537986", "LiteGame.Settings.DisplayOptions" },
            new[] { "Assets/LiteGame/Settings/GraphicsOptions.cs", "d439cf75e1d77bc4aaff5dfa6a20a466", "LiteGame.Settings.GraphicsOptions" },
        };

        [Test]
        public void AllSettingsSourcesKeepGuidTypeNamespaceAndUniqueProductOwner()
        {
            Assert.IsFalse(System.IO.Directory.Exists("Assets/LiteGame/Modules/Settings"));
            Assert.IsFalse(System.IO.File.Exists("Assets/LiteGame/Modules/Settings.meta"));
            var assemblies = UnityEditor.Compilation.CompilationPipeline.GetAssemblies();
            foreach (var source in SettingsSources)
            {
                string path = source[0];
                Assert.IsTrue(System.IO.File.Exists(path), path);
                string ns = System.IO.Path.GetDirectoryName(path).Replace('\\', '.').Replace('/', '.').Substring("Assets.".Length);
                StringAssert.Contains("namespace " + ns, System.IO.File.ReadAllText(path), path);
                Assert.AreEqual(source[1], UnityEditor.AssetDatabase.AssetPathToGUID(path), path);
                Assert.AreEqual(path, UnityEditor.AssetDatabase.GUIDToAssetPath(source[1]), source[1]);
                Assert.IsNotNull(UnityEditor.AssetDatabase.LoadAssetAtPath<UnityEditor.MonoScript>(path), path);
                var type = typeof(global::LiteGame.Settings.ProductSettings).Assembly.GetType(source[2], true);
                Assert.AreEqual(ns, type.Namespace, path);
                var owners = System.Linq.Enumerable.Where(assemblies, a => System.Linq.Enumerable.Any(a.sourceFiles,
                    file => file.Replace('\\', '/') == path));
                CollectionAssert.AreEqual(new[] { "LiteGame" }, System.Linq.Enumerable.ToArray(System.Linq.Enumerable.Select(owners, a => a.name)), path);
            }
            var guids = new System.Collections.Generic.Dictionary<string, int>();
            foreach (string root in new[] { "Assets", "Packages" })
            foreach (string meta in System.IO.Directory.GetFiles(root, "*.meta", System.IO.SearchOption.AllDirectories))
            {
                var match = System.Text.RegularExpressions.Regex.Match(System.IO.File.ReadAllText(meta), @"(?m)^guid: ([a-f0-9]{32})\r?$");
                if (!match.Success) continue;
                string guid = match.Groups[1].Value;
                guids[guid] = guids.TryGetValue(guid, out int count) ? count + 1 : 1;
            }
            foreach (var source in SettingsSources) Assert.AreEqual(1, guids[source[1]], source[0]);
        }

        [Test]
        public void SettingsPagePortSharesProductAssemblyAndHasRealTestSubstitute()
        {
            var port = typeof(global::LiteGame.Settings.ISettingsPagePort);
            Assert.AreEqual(typeof(global::LiteGame.Settings.ProductSettings).Assembly, port.Assembly);
            Assert.IsTrue(port.IsAssignableFrom(typeof(global::LiteGame.Settings.ProductSettings)));
            var fixture = Assembly.Load("LiteGame.UI.PlayModeTests").GetType("LiteGame.Tests.UI.PlayMode.SettingsPagePlayModeTests", true);
            var fake = fixture.GetNestedType("FakeSettingsPort", BindingFlags.NonPublic);
            Assert.IsNotNull(fake);
            Assert.IsTrue(port.IsAssignableFrom(fake));
            Assert.AreNotEqual(typeof(global::LiteGame.Settings.ProductSettings), fake);
        }
    }
}

namespace LiteGame.Tests.EditMode
{
    public sealed class B3cMapDirectoryEditModeTests : LiteTesting.Unity.UnityTestBase
    {
        private static readonly string[][] MapSources =
        {
            new[] { "IMapProvider", "518e8158de663c645baa0a454b6fabca" },
            new[] { "MapOption", "a3c463cede8192b4b86f9d09ba3adef0" },
            new[] { "BattleScenes", "f8ee6078cc4041645a00b619907b1f12" },
            new[] { "MapBoundsMarker", "4515e8301d1a5fc4b89b9d61d6ac12d2" },
            new[] { "MapProvider", "a3c143cde2c97e04296abadc03acd895" },
        };

        [Test]
        public void AllFiveMapSourcesKeepGuidNamespaceAndUniqueRealProductOwner()
        {
            Assert.IsFalse(System.IO.Directory.Exists("Assets/LiteGame/Map"));
            Assert.IsFalse(System.IO.File.Exists("Assets/LiteGame/Map.meta"));
            Assert.IsFalse(UnityEditor.AssetDatabase.IsValidFolder("Assets/LiteGame/Map"));
            Assert.AreEqual("1dd505a57a80da9449fa6ed43e304f72", UnityEditor.AssetDatabase.AssetPathToGUID("Assets/LiteGame/Battle/Map"));
            Assert.AreEqual("Assets/LiteGame/Battle/Map", UnityEditor.AssetDatabase.GUIDToAssetPath("1dd505a57a80da9449fa6ed43e304f72"));
            Assert.IsFalse(System.IO.Directory.Exists("Assets/LiteGame/Modules/Map"));
            Assert.IsFalse(System.IO.File.Exists("Assets/LiteGame/Modules/Map.meta"));
            CollectionAssert.IsSubsetOf(System.Linq.Enumerable.Select(MapSources, s => s[0] + ".cs"),
                System.Linq.Enumerable.Select(System.IO.Directory.GetFiles("Assets/LiteGame/Battle/Map", "*.cs"), System.IO.Path.GetFileName));
            var assemblies = UnityEditor.Compilation.CompilationPipeline.GetAssemblies();
            foreach (var source in MapSources)
            {
                string path = "Assets/LiteGame/Battle/Map/" + source[0] + ".cs";
                Assert.AreEqual(source[1], UnityEditor.AssetDatabase.AssetPathToGUID(path), path);
                Assert.AreEqual(path, UnityEditor.AssetDatabase.GUIDToAssetPath(source[1]), path);
                StringAssert.Contains("namespace LiteGame.Battle.Map", System.IO.File.ReadAllText(path), path);
                var script = UnityEditor.AssetDatabase.LoadAssetAtPath<UnityEditor.MonoScript>(path);
                Assert.IsNotNull(script, path);
                var type = typeof(LiteGame.Battle.Map.MapProvider).Assembly.GetType("LiteGame.Battle.Map." + source[0], true);
                Assert.AreEqual("LiteGame.Battle.Map", type.Namespace, path);
                if (typeof(MonoBehaviour).IsAssignableFrom(type)) Assert.AreEqual(type, script.GetClass(), path);
                var owners = System.Linq.Enumerable.Where(assemblies, a => System.Linq.Enumerable.Any(a.sourceFiles,
                    file => file.Replace('\\', '/') == path));
                CollectionAssert.AreEqual(new[] { "LiteGame" }, System.Linq.Enumerable.Select(owners, a => a.name), path);
                foreach (var assembly in AppDomain.CurrentDomain.GetAssemblies())
                {
                    Assert.IsNull(assembly.GetType("LiteGame.Modules.Map." + source[0], false), source[0]);
                    Assert.IsNull(assembly.GetType("LiteGame.Map." + source[0], false), source[0]);
                }
            }
            var guids = new System.Collections.Generic.Dictionary<string, int>();
            foreach (string root in new[] { "Assets", "Packages" })
            foreach (string meta in System.IO.Directory.GetFiles(root, "*.meta", System.IO.SearchOption.AllDirectories))
            {
                var match = System.Text.RegularExpressions.Regex.Match(System.IO.File.ReadAllText(meta), @"(?m)^guid: ([a-f0-9]{32})\r?$");
                if (!match.Success) continue;
                string guid = match.Groups[1].Value;
                guids[guid] = guids.TryGetValue(guid, out int count) ? count + 1 : 1;
            }
            foreach (var source in MapSources) Assert.AreEqual(1, guids[source[1]], source[0]);
            Assert.AreEqual(1, guids["1dd505a57a80da9449fa6ed43e304f72"]);
            Assert.IsFalse(System.Linq.Enumerable.Any(typeof(LiteGame.Battle.Map.MapProvider).Assembly.GetTypes(),
                type => type.Namespace == "LiteGame.Map"));
            StringAssert.Contains("class MapTopology", System.IO.File.ReadAllText("Assets/LiteGame/Battle/Map/MapBoundsMarker.cs"));
        }

        [Test]
        public void MapProviderPortKeepsRealControlledTestImplementation()
        {
            LiteGame.Battle.Map.IMapProvider fake = new ControlledMapProvider();
            Assert.AreEqual(ControlledMapProvider.MapLocation, fake.ScenePath(1));
            CollectionAssert.AreEqual(new[] { ControlledMapProvider.MapLocation }, fake.ScenePaths());
            Assert.IsEmpty(fake.Options);
            Assert.Throws<NotSupportedException>(() => fake.GetMap(1));
            Assert.IsTrue(typeof(LiteGame.Battle.Map.IMapProvider).IsAssignableFrom(typeof(LiteGame.Battle.Map.MapProvider)));
            Assert.AreEqual(typeof(LiteGame.Battle.Map.MapProvider).Assembly, typeof(LiteGame.Battle.Map.IMapProvider).Assembly);
        }

        [TestCase("Assets/Scenes/Arena01.unity")]
        [TestCase("Assets/Scenes/TrainingGround.unity")]
        public void AuthoredMapBoundsResolveWithoutMissingScripts(string path)
        {
            var scene = UnityEngine.SceneManagement.SceneManager.GetSceneByPath(path);
            bool opened = !scene.isLoaded;
            if (opened) scene = UnityEditor.SceneManagement.EditorSceneManager.OpenScene(path, UnityEditor.SceneManagement.OpenSceneMode.Additive);
            try
            {
                var markers = new System.Collections.Generic.List<LiteGame.Battle.Map.MapBoundsMarker>();
                foreach (var root in scene.GetRootGameObjects())
                {
                    markers.AddRange(root.GetComponentsInChildren<LiteGame.Battle.Map.MapBoundsMarker>(true));
                    foreach (var component in root.GetComponentsInChildren<Transform>(true))
                        Assert.AreEqual(0, UnityEditor.GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(component.gameObject), path + ":" + component.name);
                }
                Assert.AreEqual(1, markers.Count, path);
                Assert.Greater(markers[0].HalfWidth, 0f, path);
                Assert.Greater(markers[0].HalfDepth, 0f, path);
                Assert.AreEqual("Assets/LiteGame/Battle/Map/MapBoundsMarker.cs", UnityEditor.AssetDatabase.GetAssetPath(UnityEditor.MonoScript.FromMonoBehaviour(markers[0])));
                Assert.IsFalse(scene.isDirty, path);
            }
            finally { if (opened) UnityEditor.SceneManagement.EditorSceneManager.CloseScene(scene, true); }
        }
    }
}

namespace LiteGame.Tests.EditMode
{
    public sealed class B3dInputDirectoryEditModeTests : LiteTesting.Unity.UnityTestBase
    {
        private static readonly string[][] InputSources =
        {
            new[] { "IIntentSource", "1a7c9f2e5b3d41a78c0e6b4d9f2a5301" },
            new[] { "ILookDevice", "4993c0017a30c26428ae36ab72d6e179" },
            new[] { "InputService", "5e8b3d0a7c9f42e6b1d5a802c4f7e936" },
            new[] { "IntentGate", "7b2e4c81d0f34f4b8a1c6e93d5f7a204" },
            new[] { "IntentVectorLimit", "e10c339e0c7334d48ac458c30bf13364" },
        };

        [NUnit.Framework.Test]
        public void AllFiveInputSourcesKeepGuidNamespaceAndUniqueRealProductOwner()
        {
            NUnit.Framework.Assert.IsFalse(System.IO.Directory.Exists("Assets/LiteGame/Input"));
            NUnit.Framework.Assert.IsFalse(System.IO.File.Exists("Assets/LiteGame/Input.meta"));
            NUnit.Framework.Assert.IsFalse(UnityEditor.AssetDatabase.IsValidFolder("Assets/LiteGame/Input"));
            NUnit.Framework.Assert.AreEqual("9f39bbfc63f71974e9c3c30537def6c3", UnityEditor.AssetDatabase.AssetPathToGUID("Assets/LiteGame/Battle/Input"));
            NUnit.Framework.Assert.AreEqual("Assets/LiteGame/Battle/Input", UnityEditor.AssetDatabase.GUIDToAssetPath("9f39bbfc63f71974e9c3c30537def6c3"));
            NUnit.Framework.Assert.IsFalse(System.IO.Directory.Exists("Assets/LiteGame/Modules/Input"));
            NUnit.Framework.Assert.IsFalse(System.IO.Directory.Exists("Assets/LiteGame/Core/Input"));
            NUnit.Framework.Assert.IsFalse(System.IO.File.Exists("Assets/LiteGame/Modules/Input.meta"));
            NUnit.Framework.Assert.IsFalse(System.IO.File.Exists("Assets/LiteGame/Core/Input.meta"));
            NUnit.Framework.CollectionAssert.IsSubsetOf(System.Linq.Enumerable.Select(InputSources, s => s[0] + ".cs"),
                System.Linq.Enumerable.Select(System.IO.Directory.GetFiles("Assets/LiteGame/Battle/Input", "*.cs"), System.IO.Path.GetFileName));
            var assemblies = UnityEditor.Compilation.CompilationPipeline.GetAssemblies();
            foreach (string path in System.IO.Directory.GetFiles("Assets/LiteGame/Battle/Input", "*.cs"))
            {
                var namespaces = System.Text.RegularExpressions.Regex.Matches(System.IO.File.ReadAllText(path), @"(?m)^namespace ([\w.]+)");
                NUnit.Framework.Assert.AreEqual(1, namespaces.Count, path);
                NUnit.Framework.Assert.AreEqual("LiteGame.Battle.Input", namespaces[0].Groups[1].Value, path);
                var owners = System.Linq.Enumerable.Where(assemblies, assembly => System.Linq.Enumerable.Any(assembly.sourceFiles,
                    file => file.Replace('\\', '/') == path.Replace('\\', '/')));
                NUnit.Framework.CollectionAssert.AreEqual(new[] { "LiteGame" }, System.Linq.Enumerable.Select(owners, assembly => assembly.name), path);
            }
            foreach (var source in InputSources)
            {
                string path = "Assets/LiteGame/Battle/Input/" + source[0] + ".cs";
                NUnit.Framework.Assert.AreEqual(source[1], UnityEditor.AssetDatabase.AssetPathToGUID(path), path);
                NUnit.Framework.Assert.AreEqual(path, UnityEditor.AssetDatabase.GUIDToAssetPath(source[1]), path);
                string code = System.IO.File.ReadAllText(path);
                var declarations = System.Text.RegularExpressions.Regex.Matches(code, @"(?m)^namespace ([\w.]+)");
                NUnit.Framework.Assert.AreEqual(1, declarations.Count, path);
                NUnit.Framework.Assert.AreEqual("LiteGame.Battle.Input", declarations[0].Groups[1].Value, path);
                NUnit.Framework.Assert.IsNotNull(UnityEditor.AssetDatabase.LoadAssetAtPath<UnityEditor.MonoScript>(path), path);
                var type = typeof(LiteGame.Battle.Input.InputService).Assembly.GetType("LiteGame.Battle.Input." + source[0], true);
                NUnit.Framework.Assert.AreEqual("LiteGame.Battle.Input", type.Namespace, path);
                var owners = System.Linq.Enumerable.Where(assemblies, a => System.Linq.Enumerable.Any(a.sourceFiles,
                    file => file.Replace('\\', '/') == path));
                NUnit.Framework.CollectionAssert.AreEqual(new[] { "LiteGame" }, System.Linq.Enumerable.Select(owners, a => a.name), path);
                foreach (var assembly in System.AppDomain.CurrentDomain.GetAssemblies())
                {
                    NUnit.Framework.Assert.IsNull(assembly.GetType("LiteGame.Modules.Input." + source[0], false), source[0]);
                    NUnit.Framework.Assert.IsNull(assembly.GetType("LiteGame.Input." + source[0], false), source[0]);
                }
            }
            var guids = new System.Collections.Generic.Dictionary<string, int>();
            foreach (string root in new[] { "Assets", "Packages" })
            foreach (string meta in System.IO.Directory.GetFiles(root, "*.meta", System.IO.SearchOption.AllDirectories))
            {
                var match = System.Text.RegularExpressions.Regex.Match(System.IO.File.ReadAllText(meta), @"(?m)^guid: ([a-f0-9]{32})\r?$");
                if (!match.Success) continue;
                string guid = match.Groups[1].Value;
                guids[guid] = guids.TryGetValue(guid, out int count) ? count + 1 : 1;
            }
            foreach (var source in InputSources) NUnit.Framework.Assert.AreEqual(1, guids[source[1]], source[0]);
            NUnit.Framework.Assert.AreEqual(1, guids["9f39bbfc63f71974e9c3c30537def6c3"]);
            NUnit.Framework.Assert.IsFalse(System.Linq.Enumerable.Any(typeof(LiteGame.Battle.Input.InputService).Assembly.GetTypes(),
                type => type.Namespace == "LiteGame.Input"));
        }

        [NUnit.Framework.Test]
        public void IntentSourcePortKeepsRealProductionAndExistingTestImplementations()
        {
            var port = typeof(LiteGame.Battle.Input.IIntentSource);
            NUnit.Framework.Assert.IsTrue(port.IsAssignableFrom(typeof(LiteGame.Battle.Input.NewInputIntentSource)));
            var dev = System.Reflection.Assembly.Load("LiteGame.Adapters.Dev").GetType(
                "LiteGame.Adapters.Dev.Battle.AutoHeadshotRig+AutoAimHeadshotSource", true);
            NUnit.Framework.Assert.IsNotNull(dev);
            NUnit.Framework.Assert.IsTrue(port.IsAssignableFrom(dev));
            using var testSource = new CompositionRootEditModeTests.DisposableInput();
            NUnit.Framework.Assert.IsInstanceOf<LiteGame.Battle.Input.IIntentSource>(testSource);
            NUnit.Framework.Assert.IsFalse(testSource.Sample(default).Handled);
            var service = new LiteGame.Battle.Input.InputService();
            service.SetSource(testSource);
            service.SampleOnRenderFrame(default);
            NUnit.Framework.Assert.IsTrue(service.TryTakeForSend(out var empty));
            NUnit.Framework.Assert.AreEqual(0f, empty.MoveX);
            NUnit.Framework.Assert.AreEqual(1, service.SampleWithNoSource);
            NUnit.Framework.Assert.IsFalse(service.TryTakeForSend(out _));
            NUnit.Framework.Assert.AreSame(typeof(LiteGame.Battle.Input.InputService).Assembly, port.Assembly);
        }
    }
}

namespace LiteGame.Tests.EditMode
{
    public sealed class B3eConcreteInputEditModeTests : LiteTesting.Unity.UnityTestBase
    {
        [NUnit.Framework.Test]
        public void RetiredInputServicePortHasNoSourceAssetReferenceOrLoadedCompatibilityType()
        {
            const string retiredPath = "Assets/LiteGame/Input/IInputService.cs";
            const string retiredGuid = "9d4a1e37c8b6425f9e0a3d7b1c6f8529";
            const string battleRetiredPath = "Assets/LiteGame/Battle/Input/IInputService.cs";
            NUnit.Framework.Assert.IsFalse(System.IO.File.Exists(battleRetiredPath));
            NUnit.Framework.Assert.IsFalse(System.IO.File.Exists(battleRetiredPath + ".meta"));
            NUnit.Framework.Assert.IsEmpty(UnityEditor.AssetDatabase.AssetPathToGUID(
                battleRetiredPath, UnityEditor.AssetPathToGUIDOptions.OnlyExistingAssets));
            NUnit.Framework.Assert.IsFalse(System.IO.File.Exists(retiredPath));
            NUnit.Framework.Assert.IsFalse(System.IO.File.Exists(retiredPath + ".meta"));
            NUnit.Framework.Assert.IsEmpty(UnityEditor.AssetDatabase.AssetPathToGUID(
                retiredPath, UnityEditor.AssetPathToGUIDOptions.OnlyExistingAssets));
            NUnit.Framework.Assert.IsNull(UnityEditor.AssetDatabase.LoadAssetAtPath<UnityEditor.MonoScript>(retiredPath));
            foreach (var assembly in System.AppDomain.CurrentDomain.GetAssemblies())
            foreach (string name in new[] { "LiteGame.Input.IInputService", "LiteGame.Modules.Input.IInputService", "LiteGame.Battle.Input.IInputService" })
                NUnit.Framework.Assert.IsNull(assembly.GetType(name, false), assembly.FullName + ":" + name);
            foreach (string root in new[] { "Assets", "Packages" })
            foreach (string path in System.IO.Directory.GetFiles(root, "*", System.IO.SearchOption.AllDirectories))
            {
                string extension = System.IO.Path.GetExtension(path);
                if (extension != ".meta" && extension != ".unity" && extension != ".prefab" && extension != ".asset"
                    && extension != ".mat" && extension != ".controller" && extension != ".anim") continue;
                NUnit.Framework.StringAssert.DoesNotContain(retiredGuid, System.IO.File.ReadAllText(path), path);
            }
            foreach (string project in System.IO.Directory.GetFiles("Tests", "*.csproj", System.IO.SearchOption.AllDirectories))
                NUnit.Framework.StringAssert.DoesNotContain("IInputService.cs", System.IO.File.ReadAllText(project), project);
        }

        [NUnit.Framework.Test]
        public void ConcreteInputConsumerKeepsExistingIntentSourceReplacementSeam()
        {
            var service = typeof(LiteGame.Battle.Input.InputService);
            NUnit.Framework.Assert.IsTrue(service.IsSealed);
            var tick = typeof(global::LiteGame.Battle.Session.Runtime.IBattleRun).GetMethod("Tick");
            NUnit.Framework.CollectionAssert.AreEqual(new[] { typeof(float), service },
                System.Linq.Enumerable.Select(tick.GetParameters(), parameter => parameter.ParameterType));
            var port = typeof(LiteGame.Battle.Input.IIntentSource);
            NUnit.Framework.Assert.AreEqual(port, service.GetProperty("Source").PropertyType);
            NUnit.Framework.Assert.IsNotNull(service.GetMethod("SetSource", new[] { port }));
            NUnit.Framework.Assert.IsTrue(port.IsAssignableFrom(typeof(LiteGame.Battle.Input.NewInputIntentSource)));
            var dev = System.Reflection.Assembly.Load("LiteGame.Adapters.Dev").GetType(
                "LiteGame.Adapters.Dev.Battle.AutoHeadshotRig+AutoAimHeadshotSource", true);
            NUnit.Framework.Assert.IsTrue(port.IsAssignableFrom(dev));
            using var replacement = new CompositionRootEditModeTests.DisposableInput();
            var input = new LiteGame.Battle.Input.InputService();
            input.SetSource(replacement);
            NUnit.Framework.Assert.AreSame(replacement, input.Source);
        }
    }
}

namespace LiteGame.Tests.EditMode
{
    public sealed class B3fInputDeviceMigrationEditModeTests
    {
        private static readonly string[][] Assets = {
            new[] { "NewInputIntentSource.cs", "9e4b2f8d5a1c73648b2e9f4d0a7c6152", "NewInputIntentSource.cs" },
            new[] { "Player.cs", "9a29725d58bd3d54ab0d21d3fbb3c71f", "Actions/Player.cs" },
            new[] { "Player.inputactions", "a279a3b893e80d944989e66d9ece735a", "Actions/Player.inputactions" }
        };

        [NUnit.Framework.Test]
        public void DeviceAssetsKeepGuidsAndActualLiteGameCompilationOwnership()
        {
            var assemblies = UnityEditor.Compilation.CompilationPipeline.GetAssemblies();
            foreach (var asset in Assets)
            {
                string path = "Assets/LiteGame/Battle/Input/" + asset[0];
                NUnit.Framework.Assert.AreEqual(asset[1], UnityEditor.AssetDatabase.AssetPathToGUID(path,
                    UnityEditor.AssetPathToGUIDOptions.OnlyExistingAssets));
                NUnit.Framework.Assert.AreEqual(path, UnityEditor.AssetDatabase.GUIDToAssetPath(asset[1]));
                NUnit.Framework.StringAssert.Contains("guid: " + asset[1], System.IO.File.ReadAllText(path + ".meta"));
                if (!path.EndsWith(".cs", System.StringComparison.Ordinal)) continue;
                var script = UnityEditor.AssetDatabase.LoadAssetAtPath<UnityEditor.MonoScript>(path);
                NUnit.Framework.Assert.IsNotNull(script, path);
                NUnit.Framework.Assert.AreEqual("LiteGame.dll", UnityEditor.Compilation.CompilationPipeline.GetAssemblyNameFromScriptPath(path));
                NUnit.Framework.CollectionAssert.AreEqual(new[] { "LiteGame" }, System.Linq.Enumerable.Select(
                    System.Linq.Enumerable.Where(assemblies, a => System.Linq.Enumerable.Any(a.sourceFiles,
                        source => source.Replace('\\', '/') == path)), a => a.name));
            }
            NUnit.Framework.Assert.AreEqual("LiteGame.Battle.Input", typeof(LiteGame.Battle.Input.NewInputIntentSource).Namespace);
            NUnit.Framework.Assert.AreEqual("LiteGame.Battle.Input", typeof(LiteGame.Battle.Input.PlayerInputActions).Namespace);
            foreach (var assembly in System.AppDomain.CurrentDomain.GetAssemblies())
            foreach (string name in new[] { "LiteGame.NewInputIntentSource", "LiteGame.PlayerInputActions", "LiteGame.Input.NewInputIntentSource", "LiteGame.Input.PlayerInputActions" })
                NUnit.Framework.Assert.IsNull(assembly.GetType(name, false), name);
        }

        [NUnit.Framework.Test]
        public void RealImporterAndGeneratedWrapperRetainActionAndBindingIds()
        {
            const string path = "Assets/LiteGame/Battle/Input/Player.inputactions";
            using (var sha = System.Security.Cryptography.SHA256.Create())
                NUnit.Framework.Assert.AreEqual("37e87c5b68185e5b362842071137ba7d3b5eb24be7e5075cde99295af49e4018",
                    System.BitConverter.ToString(sha.ComputeHash(System.IO.File.ReadAllBytes(path))).Replace("-", "").ToLowerInvariant());
            var importer = new UnityEditor.SerializedObject(UnityEditor.AssetImporter.GetAtPath(path));
            NUnit.Framework.Assert.IsTrue(importer.FindProperty("m_GenerateWrapperCode").boolValue);
            NUnit.Framework.Assert.AreEqual("LiteGame.Battle.Input", importer.FindProperty("m_WrapperCodeNamespace").stringValue);
            NUnit.Framework.Assert.AreEqual("PlayerInputActions", importer.FindProperty("m_WrapperClassName").stringValue);
            NUnit.Framework.Assert.IsEmpty(importer.FindProperty("m_WrapperCodePath").stringValue);
            string generated = System.IO.File.ReadAllText("Assets/LiteGame/Battle/Input/Player.cs");
            NUnit.Framework.StringAssert.Contains("from " + path, generated);
            var imported = UnityEditor.AssetDatabase.LoadAssetAtPath<UnityEngine.InputSystem.InputActionAsset>(path);
            NUnit.Framework.Assert.IsNotNull(imported);
            var wrapper = new LiteGame.Battle.Input.PlayerInputActions();
            try
            {
                NUnit.Framework.Assert.AreEqual(imported.actionMaps.Count, wrapper.asset.actionMaps.Count);
                for (int mapIndex = 0; mapIndex < imported.actionMaps.Count; mapIndex++)
                {
                    var expected = imported.actionMaps[mapIndex]; var actual = wrapper.asset.actionMaps[mapIndex];
                    NUnit.Framework.Assert.AreEqual(expected.id, actual.id);
                    NUnit.Framework.CollectionAssert.AreEqual(System.Linq.Enumerable.Select(expected.actions, a => a.id),
                        System.Linq.Enumerable.Select(actual.actions, a => a.id));
                    NUnit.Framework.CollectionAssert.AreEqual(System.Linq.Enumerable.Select(expected.bindings, b => b.id + ":" + b.action + ":" + b.path),
                        System.Linq.Enumerable.Select(actual.bindings, b => b.id + ":" + b.action + ":" + b.path));
                }
            }
            finally { wrapper.Disable(); UnityEngine.Object.DestroyImmediate(wrapper.asset); }
        }

        [NUnit.Framework.Test]
        public void OldDeviceAssetsAndEmptyContainersAreRetiredWithoutCacheReset()
        {
            foreach (var asset in Assets)
            {
                string path = "Assets/LiteGame/Adapters/Unity/InputSystem/" + asset[2];
                NUnit.Framework.Assert.IsFalse(System.IO.File.Exists(path));
                NUnit.Framework.Assert.IsFalse(System.IO.File.Exists(path + ".meta"));
                NUnit.Framework.Assert.IsEmpty(UnityEditor.AssetDatabase.AssetPathToGUID(path, UnityEditor.AssetPathToGUIDOptions.OnlyExistingAssets));
                NUnit.Framework.Assert.IsNull(UnityEditor.AssetDatabase.LoadAssetAtPath<UnityEngine.Object>(path));
            }
            foreach (string path in new[] { "Assets/LiteGame/Adapters/Unity/InputSystem/Actions", "Assets/LiteGame/Adapters/Unity/InputSystem" })
            {
                NUnit.Framework.Assert.IsFalse(System.IO.Directory.Exists(path));
                NUnit.Framework.Assert.IsFalse(System.IO.File.Exists(path + ".meta"));
                NUnit.Framework.Assert.IsFalse(UnityEditor.AssetDatabase.IsValidFolder(path));
                NUnit.Framework.Assert.IsEmpty(UnityEditor.AssetDatabase.AssetPathToGUID(path, UnityEditor.AssetPathToGUIDOptions.OnlyExistingAssets));
            }
        }

        [NUnit.Framework.Test]
        public void BorrowedActionsEnableSampleDisableAndCanBeReusedAfterSourceDispose()
        {
            var actions = new LiteGame.Battle.Input.PlayerInputActions();
            try
            {
                NUnit.Framework.Assert.IsFalse(actions.GamePlay.enabled);
                var source = new LiteGame.Battle.Input.NewInputIntentSource(actions);
                NUnit.Framework.Assert.IsTrue(actions.GamePlay.enabled);
                NUnit.Framework.Assert.IsTrue(source.Sample(default).Handled);
                source.Dispose(); source.Dispose();
                NUnit.Framework.Assert.IsFalse(actions.GamePlay.enabled);
                NUnit.Framework.Assert.IsFalse(source.Sample(default).Handled);
                NUnit.Framework.Assert.IsNotNull(actions.asset);
                using var next = new LiteGame.Battle.Input.NewInputIntentSource(actions);
                NUnit.Framework.Assert.IsTrue(actions.GamePlay.enabled);
                NUnit.Framework.Assert.IsTrue(next.Sample(default).Handled);
            }
            finally { actions.Disable(); UnityEngine.Object.DestroyImmediate(actions.asset); }
        }
    }
}
