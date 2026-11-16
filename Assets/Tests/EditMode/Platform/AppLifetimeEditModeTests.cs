using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Threading;
using Cysharp.Threading.Tasks;
using LiteFramework;
using LiteTesting;
using LiteTesting.Unity;
using NUnit.Framework;
using UnityEngine;
using LiteFramework.Core.Scope;
using LiteFramework.Hosting.Lifecycle;


namespace LiteGame.Tests.EditMode
{
    /// <summary>
    /// AppLifetime 桥用例（守平台消息转发、有界退出 3000ms、wantsToQuit 先拦后放、ForceReleaseRoot 兜底）。
    /// 段已归零：夹具用 IDisposable + 线性组合根，不引入已废除的装配段替身。
    /// </summary>
    public sealed class AppLifetimeEditModeTests : UnityTestBase
    {
        private sealed class FlagResource : IDisposable
        {
            public bool Disposed;
            public void Dispose() => Disposed = true;
        }

        private GameObject _go;
        private AppLifetime _lifetime;
        private ClientHost _host;
        private List<string> _trace;

        [SetUp]
        protected void SetUp()
        {
            _trace = new List<string>();
            _host = new ClientHost();
            _go = new GameObject("AppLifetimeTest");
            _lifetime = _go.AddComponent<AppLifetime>();
            _lifetime.Bind(_host);
        }

        [TearDown]
        protected void TearDown()
        {
            if (_go != null) UnityEngine.Object.DestroyImmediate(_go);
        }

        private void Send(string message, object arg = null)
        {
            // 编辑态 SendMessage 不派发引擎消息（ShouldRunBehaviour 断言）——生命周期转发改直调 public 方法
            switch (message)
            {
                case "OnApplicationPause": _lifetime.OnApplicationPause((bool)arg); break;
                case "OnApplicationFocus": _lifetime.OnApplicationFocus((bool)arg); break;
                case "OnLowMemory": _lifetime.OnLowMemory(); break;
                case "OnApplicationQuit": _lifetime.OnApplicationQuit(); break;
                default: throw new ArgumentException("未知消息 " + message);
            }
        }

        [Test]
        public void 平台消息_Pause_Focus_LowMemory_转发ClientHost订阅者()
        {
            int pauseCalls = 0;
            bool lastPause = true;
            int focusCalls = 0;
            int lowMemoryCalls = 0;

            _host.SubscribePause(v => { pauseCalls++; lastPause = v; });
            _host.SubscribeFocus(_ => focusCalls++);
            _host.SubscribeLowMemory(() => lowMemoryCalls++);

            Send("OnApplicationPause", true);
            Send("OnApplicationPause", false);
            Send("OnApplicationFocus", false);
            Send("OnLowMemory");

            Assert.AreEqual(2, pauseCalls);
            Assert.IsFalse(lastPause);
            Assert.AreEqual(1, focusCalls);
            Assert.AreEqual(1, lowMemoryCalls);
        }

        [Test]
        public void 正常关闭_刷新钩子执行_线性组合根优雅关闭且资源释放()
        {
            var compose = new FlagResource();
            var root = new FlagResource();
            var linearRoot = new ObservedLinearRoot(scope => scope.Register(compose));
            _host.AddPreShutdownFlush("settings", ct => { _trace.Add("flush:settings"); return UniTask.CompletedTask; });
            _host.CompositionRoot(linearRoot);

            Pump(_host.InitializeAsync());
            _host.RootScope.Register(root);
            _trace.Clear();
            Pump(_host.ShutdownAsync());

            Assert.AreEqual(new[] { "flush:settings" }, _trace.ToArray());
            Assert.AreEqual(1, linearRoot.DisposeCount, "退出路径必须跑线性组合根的优雅关闭");
            Assert.IsTrue(compose.Disposed, "组合根登记的资源必须释放");
            Assert.IsTrue(root.Disposed, "根 Scope 资源必须释放");
            Assert.AreEqual(HostState.Closed, _host.State);
            Assert.AreEqual(3000, AppLifetime.GracefulShutdownMaxMs);   // 有界退出上限仍是 3000ms
        }

        [Test]
        public void 不可逆退出_不启动跨帧关闭_同步释放根Scope且幂等()
        {
            var gate = new UniTaskCompletionSource();
            var compose = new FlagResource();
            var root = new FlagResource();
            var linearRoot = new GatedLinearRoot(gate.Task, scope => scope.Register(compose));
            _host.AddPreShutdownFlush("settings", ct => { _trace.Add("flush"); return gate.Task; });
            _host.CompositionRoot(linearRoot);

            Pump(_host.InitializeAsync());
            _host.RootScope.Register(root);
            Send("OnApplicationQuit");
            Send("OnApplicationQuit");

            Assert.IsFalse(linearRoot.DisposeStarted);
            Assert.AreEqual(1, linearRoot.ForceCount);
            Assert.IsEmpty(_trace, "不可逆退出不得启动需要后续帧的刷新");
            Assert.IsTrue(compose.Disposed, "组合根登记的资源必须释放");
            Assert.IsTrue(root.Disposed, "根 Scope 资源必须释放");
            Assert.AreEqual(HostState.Closed, _host.State);
            Assert.IsEmpty(_host.ShutdownFailures);

            gate.TrySetResult();
        }

        [Test]
        public void 未绑定Host_平台消息静默不抛()
        {
            var bare = new GameObject("BareLifetime").AddComponent<AppLifetime>();   // 未 Bind
            try
            {
                bare.OnApplicationPause(true);
                bare.OnApplicationQuit();
                Assert.Pass("未绑定时不抛出");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(bare.gameObject);
            }
        }

        [Test]
        public void WantsToQuit_编辑器放行_非编辑器先拦后放的形状受源码契约保护()
        {
            Assert.AreEqual(3000, AppLifetime.GracefulShutdownMaxMs);

            MethodInfo gate = typeof(AppLifetime).GetMethod("OnWantsToQuit", BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.IsNotNull(gate);
            Assert.AreEqual(typeof(bool), gate.ReturnType);

            // 编辑器态：交给 OnDestroy 兜底，避免拦下后无法再放行。
            Assert.IsTrue((bool)gate.Invoke(_lifetime, null));
            var bare = new GameObject("BareLifetime").AddComponent<AppLifetime>();
            try
            {
                Assert.IsTrue((bool)gate.Invoke(bare, null), "未绑定 Host 时直接放行");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(bare.gameObject);
            }

            // 非编辑器 Player 的「先拦下 → 关闭完成 → 置批准 → 二次 Quit 放行」在编辑态无法驱动，
            // 用源码契约钉住形状（改动即提醒同步核对退出链）。
            string source = File.ReadAllText(AppLifetimeSourcePath());
            StringAssert.Contains("Application.wantsToQuit += OnWantsToQuit", source);
            StringAssert.Contains("return false;", source);                  // 拦下首次退出
            StringAssert.Contains("_quitApproved = true;", source);
            StringAssert.Contains("Application.Quit();", source);            // 二次退出放行
            StringAssert.Contains("_host.ForceReleaseRoot()", source);        // 超时/未完成兜底
        }

        private static string AppLifetimeSourcePath()
        {
            string root = Directory.GetCurrentDirectory();
            while (!Directory.Exists(Path.Combine(root, "Packages", "com.litegame.framework")))
                root = Directory.GetParent(root).FullName;
            return Path.Combine(root, "Packages", "com.litegame.framework",
                "Runtime", "Hosting", "Lifecycle", "AppLifetime.cs");
        }

        private static void Pump(UniTask task)
        {
            var awaiter = task.GetAwaiter();
            while (!awaiter.IsCompleted) { }
            awaiter.GetResult();
        }

        private sealed class ObservedLinearRoot : global::LiteFramework.Hosting.Lifecycle.IClientCompositionRoot
        {
            private readonly Action<ClientScope> _wire;
            public int DisposeCount;
            public ObservedLinearRoot(Action<ClientScope> wire = null) => _wire = wire;
            public IReadOnlyList<string> Steps => Array.Empty<string>();
            public UniTask BuildAsync(ClientScope rootScope, CancellationToken ct) { _wire?.Invoke(rootScope); return UniTask.CompletedTask; }
            public UniTask WireAsync( CancellationToken ct)
            {
                return UniTask.CompletedTask;
            }
            public UniTask DisposeAsync(CancellationToken ct)
            {
                DisposeCount++;
                return UniTask.CompletedTask;
            }
            public void Tick(float delta) { }
            public void ForceDispose() { }
        }

        private sealed class GatedLinearRoot : global::LiteFramework.Hosting.Lifecycle.IClientCompositionRoot
        {
            private readonly UniTask _gate;
            private readonly Action<ClientScope> _wire;
            public bool DisposeStarted;
            public int ForceCount;
            public GatedLinearRoot(UniTask gate, Action<ClientScope> wire = null) { _gate = gate; _wire = wire; }
            public IReadOnlyList<string> Steps => Array.Empty<string>();
            public UniTask BuildAsync(ClientScope rootScope, CancellationToken ct) { _wire?.Invoke(rootScope); return UniTask.CompletedTask; }
            public UniTask WireAsync( CancellationToken ct)
            {
                return UniTask.CompletedTask;
            }
            public UniTask DisposeAsync(CancellationToken ct)
            {
                DisposeStarted = true;
                return _gate;
            }
            public void Tick(float delta) { }
            public void ForceDispose() => ForceCount++;
        }
    }
}
