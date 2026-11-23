using LiteSim.Determinism;
using System;
using System.Reflection;
using System.Linq;
using LiteFramework;
using LiteGame;
using LiteTesting.Unity;
using NUnit.Framework;
using UnityEngine;
using LiteGame.App;
using LiteGame.App.Contracts.BattleLifecycle;
using LiteGame.Dev.Probes;
using LiteGame.Bootstrap;
using LiteFramework.Adapters.Newtonsoft;
using LiteFramework.Adapters.Unity;
using LiteFramework.Adapters.YooAsset;
using LiteFramework.Core.Diagnostics;
using LiteFramework.Core.Errors;
using LiteFramework.Core.IO;
using LiteFramework.Core.Logging;
using LiteFramework.Core.Scope;
using LiteFramework.Hosting.Lifecycle;
using LiteGame.HotFramework.Audio;
using LiteFramework.Services.Content.Loading;
using LiteFramework.Services.Settings;
using LiteGame.HotFramework.Vfx;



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
            Assert.IsNull(entry.BattleLauncher);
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
        public void ProductionRoot_LateConfigLeaseIsReleasedAndLaterUnitsAreNotConstructed(bool force, bool external)
        {
            var table = new UnityEngine.TextAsset();
            var content = new GatedContent(table);
            var root = CreateRoot(content);
            var host = new ClientHost().CompositionRoot(root);
            using var cts = new System.Threading.CancellationTokenSource();
            var pending = host.InitializeAsync(cts.Token);
            Assert.IsTrue(content.ConfigStarted, "启动应等待配置表租约");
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
            finally { content.Complete(); host.ForceReleaseRoot(); UnityEngine.Object.DestroyImmediate(table); }
        }

        [Test]
        public void ProductionRoot_ConfigCancellationPropagates()
        {
            var table = new UnityEngine.TextAsset();
            var content = new GatedContent(table);
            var root = CreateRoot(content);
            var host = new ClientHost().CompositionRoot(root);
            var pending = host.InitializeAsync();
            var failure = new OperationCanceledException("config canceled");
            content.Ready.TrySetException(failure);
            try
            {
                Assert.Throws<OperationCanceledException>(() => pending.GetAwaiter().GetResult());
                Assert.IsNull(root.UI);
                Assert.IsNull(root.Entities);
                Assert.AreEqual(HostState.Closed, host.State);
            }
            finally { host.ForceReleaseRoot(); UnityEngine.Object.DestroyImmediate(table); }
        }

        [Test]
        public void ProductionRoot_StatsAreElevenOrderedUniqueReadOnlyInstancesAndOldViewClears()
        {
            var content = new GatedContent();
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
                Assert.IsNull(root.UI);
                Assert.IsNull(root.Entities);
            }
            finally { host.ForceReleaseRoot(); }
        }

        [Test]
        public void ProductionRoot_DisposedAndCanceledStartRejectBeforeFactoriesAndWireRejectsClosedRoot()
        {
            var content = new GatedContent();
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
            var content = new GatedContent();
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
                var rejected = Assert.Throws<global::LiteGame.HotFramework.UI.Runtime.UIOpenException>(() => ui.ShowAsync(1));
                Assert.AreEqual(global::LiteGame.HotFramework.UI.Runtime.UIOpenFailure.Rejected, rejected.Reason);
                Assert.Throws<ObjectDisposedException>(() => prefabs.GetAsync("closed-prefab").GetAwaiter().GetResult());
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
                Assert.IsTrue(host.RootScope.IsDisposed);
                content.ShutdownGate?.TrySetResult();
                Assert.DoesNotThrow(() => closing.GetAwaiter().GetResult());
                host.ForceReleaseRoot();
                Assert.AreEqual(1, content.Input.Disposes);
                Assert.IsEmpty(host.ShutdownFailures);
                Assert.AreEqual(HostState.Closed, host.State);
            }
            finally { content.ShutdownGate?.TrySetResult(); host.ForceReleaseRoot(); }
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
            var content = new GatedContent();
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
               
                if (original == null) files.Delete(file);
                else files.WriteAllBytes(file, original);
            }
        }

        internal sealed class DisposableInput : LiteGame.Battle.Combat.Input.Logic.IIntentSource, IDisposable
        {
            public int Disposes;
            public string Name => "B1e lifecycle input";
            public LiteGame.Battle.Combat.Input.Logic.IntentSample Sample(in LiteSim.Determinism.SimVector3 localPos) => default;
            public void Dispose() => Disposes++;
        }

        internal static LiteGame.App.Startup.CompositionRoot CreateRoot(GatedContent content)
        {
            return new LiteGame.App.Startup.CompositionRoot(
                _ => (content, new LiteFramework.Adapters.YooAsset.SceneService(content.Inner)),
                () => content.Input);
        }

        internal sealed class GatedContent : IContentService, IGenerationSink, global::LiteFramework.Services.Content.Patch.IContentCandidateRuntime
        {
            public readonly Cysharp.Threading.Tasks.UniTaskCompletionSource<AssetLease<UnityEngine.TextAsset>> Ready = new Cysharp.Threading.Tasks.UniTaskCompletionSource<AssetLease<UnityEngine.TextAsset>>();
            public readonly YooAssetContentService Inner = new YooAssetContentService(new FileSystem(new UnityPathProvider(), new NewtonsoftJsonSerializer()));
            public readonly AssetLease<UnityEngine.TextAsset> Lease;
            public readonly DisposableInput Input = new DisposableInput();
            public Cysharp.Threading.Tasks.UniTaskCompletionSource ShutdownGate;
            public bool Disposed;
            public int Releases;
            public bool AcquireStarted;
            public bool ConfigStarted;
            public GatedContent(UnityEngine.TextAsset table = null)
            {
                if (table != null) Lease = new AssetLease<UnityEngine.TextAsset>("config", table, _ => Releases++);
            }
            public void Complete() => Ready.TrySetResult(Lease);
            public Cysharp.Threading.Tasks.UniTask InitializeCandidateAsync(global::LiteFramework.Services.Content.Release.ReleaseManifest candidate, string candidateRoot, System.Threading.CancellationToken ct = default) => Inner.InitializeCandidateAsync(candidate, candidateRoot, ct);
            private bool _editModeInitialized;
            public bool IsInitialized => _editModeInitialized || Inner.IsInitialized;
            public Cysharp.Threading.Tasks.UniTask InitializeAsync(System.Threading.CancellationToken ct = default)
            {
                if (!UnityEngine.Application.isPlaying)
                {
                    _editModeInitialized = true;
                    return Cysharp.Threading.Tasks.UniTask.CompletedTask;
                }
                return Inner.InitializeAsync(ct);
            }
            public async Cysharp.Threading.Tasks.UniTask<AssetLease<T>> AcquireAsync<T>(string path, ContentGeneration generation = default, System.Threading.CancellationToken ct = default) where T : class
            {
                AcquireStarted = true;
                if (typeof(T) == typeof(UnityEngine.TextAsset))
                {
                    if (Lease != null)
                    {
                        ConfigStarted = true;
                        return (AssetLease<T>)(object)await Ready.Task;
                    }
                    if (!UnityEngine.Application.isPlaying)
                    {
                        var asset = UnityEditor.AssetDatabase.LoadAssetAtPath<UnityEngine.TextAsset>(path);
                        if (asset != null)
                            return new AssetLease<T>(path, (T)(object)asset, _ => Releases++);
                    }
                }
                return await Inner.AcquireAsync<T>(path, generation, ct);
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
        private const string ProductAsmdef = "Assets/LiteGame/App/LiteGame.App.asmdef";
        private const string BattleContractsAssembly = "LiteGame.App.Contracts";
        private static readonly string[][] PreviousAssemblies =
        {
            new[] { "LiteGame.SimConfig", "cf5360533825a6d4780c3a173c72e1bb" },
            new[] { "LiteGame.MetaWire", "3fe2b4c069a8674469865e2db4af2f03" },
            new[] { "LiteGame.Adapters.Luban", "21251c9ac07f3284d81dfea07c7226b1" },
            new[] { "LiteGame.Adapters.Unity", "ca7a309564cf1ac4eb9e8523bb9d3a39" },
            new[] { "LiteGame", "661521b3c52c40baaaf9edf018db96ca" },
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
        public void ProductTypesAndBattleHandoffContractsHaveExplicitAssemblyOwners()
        {
            (Type Type, string Assembly)[] owners =
            {
                (typeof(ClientEntry), "LiteGame.App"),
                (typeof(LiteGame.App.Startup.CompositionRoot), "LiteGame.App"),
                (typeof(global::LiteGame.Business.Settings.Preferences.Logic.ProductSettings), "LiteGame.Logic.Business"),
                (typeof(global::LiteGame.Business.Settings.Preferences.Presentation.Page_SettingsLogic), "LiteGame.Presentation.Business"),
                (typeof(LiteGame.Battle.World.Map.Logic.MapProvider), "LiteGame.Logic.Battle"),
                (typeof(LiteGame.Battle.World.Map.Presentation.MapBoundsMarker), "LiteGame.Presentation.Battle"),
                (typeof(global::LiteGame.HotFramework.UI.Runtime.IPageCatalog), "LiteGame.HotFramework"),
            };
            foreach (var owner in owners)
                Assert.AreEqual(owner.Assembly, owner.Type.Assembly.GetName().Name, owner.Type.FullName);
            var assemblies = UnityEditor.Compilation.CompilationPipeline.GetAssemblies();
            var product = System.Linq.Enumerable.Single(assemblies, a => a.name == "LiteGame.App");
            var contracts = System.Linq.Enumerable.Single(assemblies, a => a.name == BattleContractsAssembly);
            foreach (var type in new[] { typeof(IBattleLauncher), typeof(IBattleTerminator), typeof(BattleLaunchResult) })
                Assert.AreEqual(BattleContractsAssembly, type.Assembly.GetName().Name, type.FullName);
            CollectionAssert.Contains(product.assemblyReferences, contracts);
            foreach (var source in contracts.sourceFiles)
                StringAssert.StartsWith("Assets/LiteGame/App/Contracts/", source.Replace('\\', '/'));
            Assert.IsNotEmpty(product.sourceFiles);
            string[] productSourceRoots =
            {
                "Assets/LiteGame/App/", "Assets/GameData/Generated/",
            };
            foreach (var source in product.sourceFiles)
                Assert.IsTrue(System.Linq.Enumerable.Any(productSourceRoots,
                    root => source.Replace('\\', '/').StartsWith(root, StringComparison.Ordinal)), source);
            foreach (var assembly in assemblies)
            {
                foreach (var old in PreviousAssemblies) Assert.AreNotEqual(old[0], assembly.name);
                if (assembly.name == BattleContractsAssembly
                    || System.Linq.Enumerable.Any(owners, owner => owner.Assembly == assembly.name)
                    || !assembly.name.StartsWith("LiteGame", StringComparison.Ordinal)) continue;
                if (assembly.name.StartsWith("LiteGame.Editor", StringComparison.Ordinal)
                    || assembly.name == "LiteGame.Bootstrap" || assembly.name == "LiteGame.Adapters.Dev"
                    || assembly.name == "LiteGame.Dev.WeakNet"
                    || assembly.name.Contains("Tests")) continue;
                Assert.Fail("Unexpected product assembly owner: " + assembly.name);
            }
        }

        [Test]
        public void BootstrapStaysAotDevStaysConditionalAndFriendsMatchRealConsumers()
        {
            Assert.AreEqual("LiteGame.Bootstrap", typeof(ClientEntryLoader).Assembly.GetName().Name);
            string[] hot =
            {
                "LiteSim", "LiteProtocol", "LiteCodec", BattleContractsAssembly, "LiteGame.HotFramework",
                "LiteGame.Logic.Business", "LiteGame.Presentation.Business", "LiteGame.Logic.Battle",
                "LiteGame.Presentation.Battle", "LiteGame.App",
            };
            foreach (var reference in typeof(ClientEntryLoader).Assembly.GetReferencedAssemblies())
                CollectionAssert.DoesNotContain(hot, reference.Name);
            var product = ReadDefinition(ProductAsmdef);
            CollectionAssert.DoesNotContain(product.references, "LiteGame.Adapters.Dev");
            foreach (var reference in product.references) Assert.IsFalse(reference.StartsWith("RoomServer.", StringComparison.Ordinal));
            var dev = ReadDefinition("Assets/LiteGame/Dev/LiteGame.Adapters.Dev.asmdef");
            CollectionAssert.AreEqual(new[] { "UNITY_EDITOR || DEVELOPMENT_BUILD || LITEFRAMEWORK_DEBUG" }, dev.defineConstraints);
            CollectionAssert.Contains(dev.references, "LiteGame.App");
            var friends = System.Linq.Enumerable.Select(typeof(ClientEntry).Assembly.GetCustomAttributes<System.Runtime.CompilerServices.InternalsVisibleToAttribute>(), a => a.AssemblyName);
            CollectionAssert.AreEquivalent(new[] { "LiteGame.Adapters.Dev", "LiteGame.EditModeTests", "LiteGame.Editor", "LiteGame.Editor.Core", "LiteGame.UI.PlayModeTests" }, friends);
            Assert.IsFalse(typeof(LiteGame.App.Startup.CompositionRoot).IsPublic);
        }

        [Test]
        public void LoaderActuallyConstructsProductAndLinkXmlPreservesItsAssembly()
        {
            Assert.AreEqual(typeof(ClientEntry), Type.GetType(ClientEntryLoader.EntryTypeName, true));
            Assert.IsInstanceOf<ClientEntry>(ClientEntryLoader.Load());
            var xml = System.Xml.Linq.XDocument.Load("Assets/LiteGame/link.xml");
            var preserved = System.Linq.Enumerable.Single(xml.Root.Elements("assembly"), e => (string)e.Attribute("fullname") == "LiteGame.App");
            Assert.AreEqual("all", (string)preserved.Attribute("preserve"));
            foreach (var old in PreviousAssemblies)
                Assert.IsFalse(System.Linq.Enumerable.Any(xml.Root.Elements("assembly"), e => (string)e.Attribute("fullname") == old[0]));
        }

        [Test]
        public void HybridClrSourceAndLiveSettingsUseProductAssembliesWithoutEnablingIt()
        {
            var tool = typeof(global::LiteGame.Editor.HybridCLRTool);
            var expected = new[]
            {
                "LiteSim", "LiteProtocol", "LiteCodec", BattleContractsAssembly, "LiteGame.HotFramework",
                "LiteGame.Logic.Business", "LiteGame.Presentation.Business", "LiteGame.Logic.Battle",
                "LiteGame.Presentation.Battle", "LiteGame.App",
            };
            var source = (string[])tool.GetField("RequiredHotAssemblies", BindingFlags.NonPublic | BindingFlags.Static).GetValue(null);
            CollectionAssert.AreEqual(expected, source);
            var development = (string[])tool.GetField("DevelopmentHotAssemblies", BindingFlags.NonPublic | BindingFlags.Static).GetValue(null);
            CollectionAssert.AreEqual(new[] { "LiteGame.Adapters.Dev", "LiteGame.Dev.WeakNet" }, development);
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
            Assert.AreEqual("LiteGame.App", typeof(cfg.Tables).Assembly.GetName().Name);
        }

        [TestCase("Assets/LiteGame/Bootstrap/GameEntry.cs", typeof(GameEntry))]
        [TestCase("Assets/LiteGame/Battle/World/Map/Presentation/MapBoundsMarker.cs", typeof(LiteGame.Battle.World.Map.Presentation.MapBoundsMarker))]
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
                var marker = root.GetComponentInChildren<LiteGame.Battle.World.Map.Presentation.MapBoundsMarker>();
                Assert.IsNotNull(marker);
                Assert.AreEqual(0f, marker.GroundY);
                Assert.AreEqual(global::LiteGame.Editor.Baking.Targets.TrainingGroundLayout.SeedHalfExtent, marker.HalfWidth);
                Assert.AreEqual(global::LiteGame.Editor.Baking.Targets.TrainingGroundLayout.SeedHalfExtent, marker.HalfDepth);
                marker.GroundY = 3f; marker.HalfWidth = 17f; marker.HalfDepth = 29f;
                ensure.Invoke(null, new object[] { root.transform, output });
                Assert.AreEqual(1, root.GetComponentsInChildren<LiteGame.Battle.World.Map.Presentation.MapBoundsMarker>().Length);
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

        [Test]
        public void SharedRepresentativeTypesResolveFromTheirDedicatedAssemblies()
        {
            Type[] types = { typeof(LiteSim.Config.BattleStrategyTableReader), typeof(LiteSim.Config.MapTableProjection),
                typeof(LiteSim.Config.SimConfigMapper), typeof(LiteSim.Config.TableLayout), typeof(cfg.Tbmap) };
            foreach (var type in types) Assert.AreEqual("LiteSim", type.Assembly.GetName().Name, type.FullName);
            Assert.AreEqual("LiteProtocol", typeof(LiteProtocol.MetaWire.JoinTicketInfo).Assembly.GetName().Name);
            Assert.AreEqual("LiteProtocol", typeof(LiteProtocol.MetaWire.Core.MetaError).Assembly.GetName().Name);
            Assert.AreEqual("LiteCodec", typeof(LiteCodec.PacketCodec).Assembly.GetName().Name);
        }

        [Test]
        public void AllLoadedAotAssembliesHaveNoHotAssemblyReferences()
        {
            string[] aot = { "LiteFramework", "LiteNet", "LiteGame.Bootstrap" };
            string[] hot = { "LiteGame", "LiteSim", "LiteProtocol", "LiteCodec", "LiteGame.Adapters.Dev" };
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

        [Test]
        public void ConcretePageDirectoryResolvesEveryDeclaredPageId()
        {
            var directory = global::LiteGame.App.UI.UIPageDirectory.Instance;
            global::LiteGame.HotFramework.UI.Runtime.IPageCatalog catalog = directory;
            Assert.AreNotEqual(typeof(global::LiteGame.App.UI.UIPageDirectory).Assembly, typeof(global::LiteGame.HotFramework.UI.Runtime.IPageCatalog).Assembly);
            var ids = typeof(global::LiteGame.App.Contracts.PageIds).GetFields(BindingFlags.Public | BindingFlags.Static)
                .Where(field => field.IsLiteral && field.FieldType == typeof(int))
                .Select(field => (int)field.GetRawConstantValue());
            CollectionAssert.AreEquivalent(ids, directory.All.Select(page => page.Id));
            foreach (var page in directory.All)
                Assert.AreSame(page, catalog.Get(page.Id));
            Assert.AreEqual(typeof(global::LiteGame.App.UI.UIPageDirectory),
                typeof(LiteGame.App.Startup.CompositionRoot).GetProperty("PageDirectory", BindingFlags.Instance | BindingFlags.NonPublic).PropertyType);
        }

        [Test]
        public void ConcreteLookPreferencesPreservesDefaultsCachedRefreshAndNullContract()
        {
            // No Load or Save: all reads and writes stay in the fresh settings dictionary.
            var store = new SettingService(new FileSystem(new UnityPathProvider(), new NewtonsoftJsonSerializer()));
            var settings = new global::LiteGame.Business.Settings.Preferences.Logic.GameSettings(store);
            var look = new global::LiteGame.Business.Settings.Preferences.Logic.LookPreferences(settings);
            Assert.AreEqual(global::LiteGame.Business.Settings.Preferences.Logic.ControlOptions.DefaultLookSensitivity, look.SensitivityMultiplier);
            Assert.AreEqual(global::LiteGame.Business.Settings.Preferences.Logic.ControlOptions.DefaultAdsSensitivity, look.AdsScaleMultiplier);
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
            Assert.AreEqual(global::LiteGame.Business.Settings.Preferences.Logic.ControlOptions.DefaultLookSensitivity, look.SensitivityMultiplier);
            Assert.AreEqual(global::LiteGame.Business.Settings.Preferences.Logic.ControlOptions.DefaultAdsSensitivity, look.AdsScaleMultiplier);
            Assert.IsFalse(look.InvertY);
            Assert.Throws<ArgumentNullException>(() => new global::LiteGame.Business.Settings.Preferences.Logic.LookPreferences(null));
            Assert.AreEqual(typeof(global::LiteGame.Business.Settings.Preferences.Logic.LookPreferences), typeof(global::LiteGame.Business.Settings.Preferences.Logic.ProductSettings).GetProperty("Look").PropertyType);
        }

        [Test]
        public void LanguageSetting_PersistsAcrossFreshStore_NormalizesInvalidAndNull_AndResetPersistsDefault()
        {
            string directory = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "litegame-language-" + Guid.NewGuid().ToString("N"));
            var files = new FileSystem(new LanguageTestPaths(directory), new NewtonsoftJsonSerializer());
            try
            {
                var store = new SettingService(files);
                var settings = new global::LiteGame.Business.Settings.Preferences.Logic.GameSettings(store);
                Assert.AreEqual("zh-CN", settings.Language.Get());
                settings.Language.Set("en"); store.SaveIfDirty();
                var restarted = new SettingService(files); restarted.Load();
                var fresh = new global::LiteGame.Business.Settings.Preferences.Logic.GameSettings(restarted);
                Assert.AreEqual("en", fresh.Language.Get());
                restarted.SetString("lang", "invalid");
                Assert.AreEqual("zh-CN", fresh.Language.Get());
                fresh.Language.Set(null);
                Assert.AreEqual("zh-CN", fresh.Language.Get());
                fresh.Language.Set("en"); fresh.ResetAll(); restarted.SaveIfDirty();
                var resetStore = new SettingService(files); resetStore.Load();
                Assert.AreEqual("zh-CN", new global::LiteGame.Business.Settings.Preferences.Logic.GameSettings(resetStore).Language.Get());
                Assert.AreEqual("zh-CN", global::LiteGame.Business.Settings.Preferences.Logic.Contracts.LanguageOptions.CodeAt(-1));
                Assert.AreEqual("zh-CN", global::LiteGame.Business.Settings.Preferences.Logic.Contracts.LanguageOptions.CodeAt(int.MaxValue));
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

        [Test]
        public void SettingsPagePortSharesProductAssemblyAndHasRealTestSubstitute()
        {
            var port = typeof(global::LiteGame.Business.Settings.Preferences.Logic.Contracts.ISettingsPagePort);
            Assert.AreEqual(typeof(global::LiteGame.Business.Settings.Preferences.Logic.ProductSettings).Assembly, port.Assembly);
            Assert.IsTrue(port.IsAssignableFrom(typeof(global::LiteGame.Business.Settings.Preferences.Logic.ProductSettings)));
            var fixture = Assembly.Load("LiteGame.UI.PlayModeTests").GetType("LiteGame.Tests.UI.PlayMode.SettingsPagePlayModeTests", true);
            var fake = fixture.GetNestedType("FakeSettingsPort", BindingFlags.NonPublic);
            Assert.IsNotNull(fake);
            Assert.IsTrue(port.IsAssignableFrom(fake));
            Assert.AreNotEqual(typeof(global::LiteGame.Business.Settings.Preferences.Logic.ProductSettings), fake);
        }
    }
}

namespace LiteGame.Tests.EditMode
{
    public sealed class B3cMapDirectoryEditModeTests : LiteTesting.Unity.UnityTestBase
    {

        [Test]
        public void MapProviderPortKeepsRealControlledTestImplementation()
        {
            LiteGame.Battle.World.Map.Logic.Contracts.IMapProvider fake = new ControlledMapProvider();
            Assert.AreEqual(ControlledMapProvider.MapLocation, fake.ScenePath(1));
            CollectionAssert.AreEqual(new[] { ControlledMapProvider.MapLocation }, fake.ScenePaths());
            Assert.IsEmpty(fake.Options);
            Assert.Throws<NotSupportedException>(() => fake.GetMap(1));
            Assert.IsTrue(typeof(LiteGame.Battle.World.Map.Logic.Contracts.IMapProvider).IsAssignableFrom(typeof(LiteGame.Battle.World.Map.Logic.MapProvider)));
            Assert.AreEqual(typeof(LiteGame.Battle.World.Map.Logic.MapProvider).Assembly, typeof(LiteGame.Battle.World.Map.Logic.Contracts.IMapProvider).Assembly);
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
                var markers = new System.Collections.Generic.List<LiteGame.Battle.World.Map.Presentation.MapBoundsMarker>();
                foreach (var root in scene.GetRootGameObjects())
                {
                    markers.AddRange(root.GetComponentsInChildren<LiteGame.Battle.World.Map.Presentation.MapBoundsMarker>(true));
                    foreach (var component in root.GetComponentsInChildren<Transform>(true))
                        Assert.AreEqual(0, UnityEditor.GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(component.gameObject), path + ":" + component.name);
                }
                Assert.AreEqual(1, markers.Count, path);
                Assert.Greater(markers[0].HalfWidth, 0f, path);
                Assert.Greater(markers[0].HalfDepth, 0f, path);
                Assert.AreEqual("Assets/LiteGame/Battle/World/Map/Presentation/MapBoundsMarker.cs", UnityEditor.AssetDatabase.GetAssetPath(UnityEditor.MonoScript.FromMonoBehaviour(markers[0])));
                Assert.IsFalse(scene.isDirty, path);
            }
            finally { if (opened) UnityEditor.SceneManagement.EditorSceneManager.CloseScene(scene, true); }
        }
    }
}

namespace LiteGame.Tests.EditMode
{
    public sealed class B3eConcreteInputEditModeTests : LiteTesting.Unity.UnityTestBase
    {

        [NUnit.Framework.Test]
        public void ConcreteInputConsumerKeepsExistingIntentSourceReplacementSeam()
        {
            var service = typeof(LiteGame.Battle.Combat.Input.Logic.InputService);
            NUnit.Framework.Assert.IsTrue(service.IsSealed);
            var tick = typeof(global::LiteGame.Battle.Session.Online.Logic.Contracts.IBattleRun).GetMethod("Tick");
            NUnit.Framework.CollectionAssert.AreEqual(new[] { typeof(float), service },
                System.Linq.Enumerable.Select(tick.GetParameters(), parameter => parameter.ParameterType));
            var port = typeof(LiteGame.Battle.Combat.Input.Logic.IIntentSource);
            NUnit.Framework.Assert.AreSame(service.Assembly, port.Assembly);
            NUnit.Framework.Assert.AreEqual(port, service.GetProperty("Source").PropertyType);
            NUnit.Framework.Assert.IsNotNull(service.GetMethod("SetSource", new[] { port }));
            NUnit.Framework.Assert.IsTrue(port.IsAssignableFrom(typeof(LiteGame.Battle.Combat.Input.Presentation.NewInputIntentSource)));

            using var replacement = new CompositionRootEditModeTests.DisposableInput();
            var input = new LiteGame.Battle.Combat.Input.Logic.InputService();
            input.SetSource(replacement);
            NUnit.Framework.Assert.AreSame(replacement, input.Source);
            input.SampleOnRenderFrame(default);
            NUnit.Framework.Assert.IsTrue(input.TryTakeForSend(out var empty));
            NUnit.Framework.Assert.AreEqual(0f, empty.MoveX);
            NUnit.Framework.Assert.AreEqual(1, input.SampleWithNoSource);
            NUnit.Framework.Assert.IsFalse(input.TryTakeForSend(out _));

            var rig = new LiteGame.Battle.Dev.AutoHeadshotRig(new LiteSim.World.SimWorldState(), 1);
            rig.Enable(input);
            try
            {
                NUnit.Framework.Assert.IsNotNull(input.Source);
                NUnit.Framework.Assert.AreNotSame(replacement, input.Source);
            }
            finally { rig.Disable(); }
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
                string path = "Assets/LiteGame/Battle/Combat/Input/Presentation/" + asset[0];
                NUnit.Framework.Assert.AreEqual(asset[1], UnityEditor.AssetDatabase.AssetPathToGUID(path,
                    UnityEditor.AssetPathToGUIDOptions.OnlyExistingAssets));
                NUnit.Framework.Assert.AreEqual(path, UnityEditor.AssetDatabase.GUIDToAssetPath(asset[1]));
                NUnit.Framework.StringAssert.Contains("guid: " + asset[1], System.IO.File.ReadAllText(path + ".meta"));
                if (!path.EndsWith(".cs", System.StringComparison.Ordinal)) continue;
                var script = UnityEditor.AssetDatabase.LoadAssetAtPath<UnityEditor.MonoScript>(path);
                NUnit.Framework.Assert.IsNotNull(script, path);
                NUnit.Framework.Assert.AreEqual("LiteGame.Presentation.Battle.dll", UnityEditor.Compilation.CompilationPipeline.GetAssemblyNameFromScriptPath(path));
                NUnit.Framework.CollectionAssert.AreEqual(new[] { "LiteGame.Presentation.Battle" }, System.Linq.Enumerable.Select(
                    System.Linq.Enumerable.Where(assemblies, a => System.Linq.Enumerable.Any(a.sourceFiles,
                        source => source.Replace('\\', '/') == path)), a => a.name));
            }
            NUnit.Framework.Assert.AreEqual("LiteGame.Battle.Combat.Input.Presentation", typeof(LiteGame.Battle.Combat.Input.Presentation.NewInputIntentSource).Namespace);
            NUnit.Framework.Assert.AreEqual("LiteGame.Battle.Combat.Input.Presentation", typeof(LiteGame.Battle.Combat.Input.Presentation.PlayerInputActions).Namespace);
            foreach (var assembly in System.AppDomain.CurrentDomain.GetAssemblies())
            foreach (string name in new[] { "LiteGame.NewInputIntentSource", "LiteGame.PlayerInputActions", "LiteGame.Input.NewInputIntentSource", "LiteGame.Input.PlayerInputActions" })
                NUnit.Framework.Assert.IsNull(assembly.GetType(name, false), name);
        }

        [NUnit.Framework.Test]
        public void RealImporterAndGeneratedWrapperRetainActionAndBindingIds()
        {
            const string path = "Assets/LiteGame/Battle/Combat/Input/Presentation/Player.inputactions";
            var utf8 = System.Text.Encoding.UTF8;
            // 用仓库的 LF 形式校验输入动作资产，允许 Windows 检出的 CRLF。
            string actionJson = utf8.GetString(System.IO.File.ReadAllBytes(path)).Replace("\r\n", "\n");
            using (var sha = System.Security.Cryptography.SHA256.Create())
                NUnit.Framework.Assert.AreEqual("37e87c5b68185e5b362842071137ba7d3b5eb24be7e5075cde99295af49e4018",
                    System.BitConverter.ToString(sha.ComputeHash(utf8.GetBytes(actionJson))).Replace("-", "").ToLowerInvariant());
            var importer = new UnityEditor.SerializedObject(UnityEditor.AssetImporter.GetAtPath(path));
            NUnit.Framework.Assert.IsTrue(importer.FindProperty("m_GenerateWrapperCode").boolValue);
            NUnit.Framework.Assert.AreEqual("LiteGame.Battle.Combat.Input.Presentation", importer.FindProperty("m_WrapperCodeNamespace").stringValue);
            NUnit.Framework.Assert.AreEqual("PlayerInputActions", importer.FindProperty("m_WrapperClassName").stringValue);
            NUnit.Framework.Assert.IsEmpty(importer.FindProperty("m_WrapperCodePath").stringValue);
            string generated = System.IO.File.ReadAllText("Assets/LiteGame/Battle/Combat/Input/Presentation/Player.cs");
            NUnit.Framework.StringAssert.Contains("from " + path, generated);
            var imported = UnityEditor.AssetDatabase.LoadAssetAtPath<UnityEngine.InputSystem.InputActionAsset>(path);
            NUnit.Framework.Assert.IsNotNull(imported);
            var wrapper = new LiteGame.Battle.Combat.Input.Presentation.PlayerInputActions();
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
        public void BorrowedActionsEnableSampleDisableAndCanBeReusedAfterSourceDispose()
        {
            var actions = new LiteGame.Battle.Combat.Input.Presentation.PlayerInputActions();
            try
            {
                NUnit.Framework.Assert.IsFalse(actions.GamePlay.enabled);
                var source = new LiteGame.Battle.Combat.Input.Presentation.NewInputIntentSource(actions);
                NUnit.Framework.Assert.IsTrue(actions.GamePlay.enabled);
                NUnit.Framework.Assert.IsTrue(source.Sample(default).Handled);
                source.Dispose(); source.Dispose();
                NUnit.Framework.Assert.IsFalse(actions.GamePlay.enabled);
                NUnit.Framework.Assert.IsFalse(source.Sample(default).Handled);
                NUnit.Framework.Assert.IsNotNull(actions.asset);
                using var next = new LiteGame.Battle.Combat.Input.Presentation.NewInputIntentSource(actions);
                NUnit.Framework.Assert.IsTrue(actions.GamePlay.enabled);
                NUnit.Framework.Assert.IsTrue(next.Sample(default).Handled);
            }
            finally { actions.Disable(); UnityEngine.Object.DestroyImmediate(actions.asset); }
        }
    }
}
