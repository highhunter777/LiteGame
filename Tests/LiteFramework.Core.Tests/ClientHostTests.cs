using System;
using System.Collections.Generic;
using System.Threading;
using Cysharp.Threading.Tasks;
using LiteFramework.Hosting.Lifecycle;
using Xunit;
using LiteFramework.Core.Scope;


namespace LiteFramework.Tests
{
    /// <summary>
    /// 客户端宿主用例：守刷新钩子顺序/异常聚合、并发与幂等关闭、取消路径根释放、平台事件隔离、装配密封与静态清理。
    /// 段的注册序/拓扑序/逐段作用域随段归零删除；装配取消路径改由线性组合根 <c>WireAsync</c> 触发。
    /// </summary>
    public sealed class ClientHostTests
    {
        /// <summary>同步泵：把 UniTask 驱动到完成（测试内无 PlayerLoop）。</summary>
        private static void Pump(UniTask task)
        {
            var awaiter = task.GetAwaiter();
            while (!awaiter.IsCompleted) { }
            awaiter.GetResult();
        }

        [Fact]
        public void 初始化_主链完成后进入运行态并密封装配()
        {
            var host = new ClientHost();

            Pump(host.InitializeAsync());

            Assert.Equal(HostState.Running, host.State);
            Assert.NotNull(host.RootScope);
            Assert.NotNull(host.AssemblyReport);                 // 报告仍由装配账本产出（段序为空）
            Assert.Empty(host.AssemblyReport.Steps);
        }

        [Fact]
        public void 初始化失败_释放根Scope并进入关闭终态_原异常上抛()
        {
            var boom = new InvalidOperationException("组合根构造失败");
            var host = new ClientHost();
            host.CompositionRoot(new ThrowingLinearRoot(boom, failInBuild: true));

            var ex = Assert.Throws<InvalidOperationException>(() => Pump(host.InitializeAsync()));

            Assert.Same(boom, ex);
            Assert.Equal(HostState.Closed, host.State);
            Assert.NotNull(host.RootScope);
            Assert.True(host.RootScope.IsDisposed);
            Assert.Null(host.AssemblyReport);                    // 失败/取消路径无报告
        }

        [Fact]
        public void 关闭_幂等且并发第二调用等待首次完成()
        {
            var gate = new UniTaskCompletionSource();
            var linearRoot = new GatedLinearRoot(gate.Task);
            var host = new ClientHost();
            host.CompositionRoot(linearRoot);

            Pump(host.InitializeAsync());

            var first = host.ShutdownAsync();                    // 挂在组合根 DisposeAsync 的 gate 上
            var second = host.ShutdownAsync();
            Assert.False(second.Status.IsCompleted(), "第二调用必须等待首次关闭，而不是立即返回");

            gate.TrySetResult();
            Pump(first);
            Pump(second);
            Pump(host.ShutdownAsync());                          // 重复关闭不再执行

            Assert.Equal(1, linearRoot.DisposeCount);
            Assert.Equal(HostState.Closed, host.State);
            Assert.True(host.RootScope.IsDisposed);
        }

        [Fact]
        public void 退出前刷新钩子_按登记顺序执行_失败聚合不阻断()
        {
            var trace = new List<string>();
            var host = new ClientHost();
            host.AddPreShutdownFlush("settings", ct => { trace.Add("flush:settings"); return UniTask.CompletedTask; });
            host.AddPreShutdownFlush("telemetry", ct => { trace.Add("flush:telemetry"); throw new InvalidOperationException("遥测炸"); });
            host.AddPreShutdownFlush("lastlog", ct => { trace.Add("flush:lastlog"); return UniTask.CompletedTask; });

            Pump(host.InitializeAsync());
            Pump(host.ShutdownAsync());

            Assert.Equal(new[] { "flush:settings", "flush:telemetry", "flush:lastlog" }, trace.ToArray());
            Assert.Single(host.ShutdownFailures);
        }

        // ---- ClientScope ----

        [Fact]
        public void 作用域_LIFO释放_单项异常隔离_幂等()
        {
            var trace = new List<string>();
            var scope = new ClientScope("test");

            scope.Register(new Tracer(trace, "first"));
            scope.Register(new Tracer(trace, "second"));
            scope.Register(new BoomDisposer());

            scope.Dispose();
            Assert.Equal(new[] { "release:second", "release:first" }, trace.ToArray());
            Assert.Single(scope.DisposeFailures);
            Assert.True(scope.IsDisposed);
            Assert.Equal(0, scope.OwnedCount);

            scope.Dispose();
            Assert.Equal(2, trace.Count);
        }

        [Fact]
        public void 作用域_登记进已死作用域_就地释放并显性失败()
        {
            var trace = new List<string>();
            var scope = new ClientScope("test");
            scope.Dispose();

            Assert.Throws<ObjectDisposedException>(() => scope.Register(new Tracer(trace, "late")));
            Assert.Equal(new[] { "release:late" }, trace.ToArray());
        }

        [Fact]
        public void 作用域_父子取消链接_父取消级联子孙()
        {
            var root = new ClientScope("root");
            var child = new ClientScope("account", root);
            var grand = new ClientScope("match", child);

            Assert.False(child.Token.IsCancellationRequested);
            root.Cancel();

            Assert.True(child.Token.IsCancellationRequested);
            Assert.True(grand.Token.IsCancellationRequested);
            Assert.False(child.IsDisposed);
            child.Dispose();
            grand.Dispose();
            root.Dispose();
        }

        [Fact]
        public void 作用域_外部令牌链接()
        {
            var cts = new CancellationTokenSource();
            var scope = new ClientScope("with-external", externalCancellationToken: cts.Token);
            Assert.False(scope.Token.IsCancellationRequested);
            cts.Cancel();
            Assert.True(scope.Token.IsCancellationRequested);
            scope.Dispose();
        }

        // ---- 平台事件 ----

        [Fact]
        public void 平台事件_转发全部订阅者_订阅者异常不阻断()
        {
            var host = new ClientHost();
            int pauseCalls = 0, focusCalls = 0, lowMemoryCalls = 0;
            bool lastPause = true;

            host.SubscribePause(v => { pauseCalls++; lastPause = v; });
            host.SubscribePause(_ => throw new InvalidOperationException("订阅者炸"));
            host.SubscribeFocus(_ => focusCalls++);
            host.SubscribeLowMemory(() => lowMemoryCalls++);

            host.RaiseApplicationPause(false);
            host.RaiseApplicationFocus(false);
            host.RaiseLowMemory();

            Assert.Equal(1, pauseCalls);
            Assert.False(lastPause);
            Assert.Equal(1, focusCalls);
            Assert.Equal(1, lowMemoryCalls);
        }

        [Fact]
        public void 静态重置_任何时候可调用()
        {
            ClientHost.ResetForEditorReload();
        }

        // ---- 装配期取消 / 关闭路径 ----

        [Fact]
        public void 装配期取消_不进入运行态且装配面密封()
        {
            using var cts = new CancellationTokenSource();
            var host = new ClientHost();
            host.CompositionRoot(new CancellingWireRoot(cts));

            Assert.ThrowsAny<OperationCanceledException>(() => Pump(host.InitializeAsync(cts.Token)));
            Assert.Equal(HostState.Closed, host.State);
            Assert.NotEqual(HostState.Running, host.State);
            Assert.Null(host.AssemblyReport);
        }

        [Fact]
        public void 关闭_取消令牌不跳过线性组合根异步关闭与根Scope释放()
        {
            var linearRoot = new CountingLinearRoot();
            var host = new ClientHost();
            host.CompositionRoot(linearRoot);
            Pump(host.InitializeAsync());
            ClientScope root = host.RootScope;
            Assert.False(root.IsDisposed);

            using (var cts = new CancellationTokenSource())
            {
                cts.Cancel();
                Pump(host.ShutdownAsync(cts.Token));             // 取消只约束组合根，不再抛给退出路径
            }

            Assert.Equal(1, linearRoot.DisposeCount);
            Assert.True(root.IsDisposed, "关闭被取消也必须释放根 Scope");
            Assert.Equal(HostState.Closed, host.State);
        }

        [Fact]
        public void 帧泵_仅运行态传原间隔_关闭挂起与Force后停泵()
        {
            var gate = new UniTaskCompletionSource();
            var root = new TickRoot(gate.Task);
            var host = new ClientHost().CompositionRoot(root);
            host.Tick(1);
            Assert.Empty(root.Deltas);
            Pump(host.InitializeAsync());
            host.Tick(0.37f);
            Assert.Equal(new[] { 0.37f }, root.Deltas);
            var closing = host.ShutdownAsync();
            host.Tick(2);
            Assert.Single(root.Deltas);
            gate.TrySetResult();
            Pump(closing);
            host.Tick(3);
            Assert.Single(root.Deltas);

            var forcedRoot = new TickRoot(UniTask.CompletedTask);
            var forced = new ClientHost().CompositionRoot(forcedRoot);
            Pump(forced.InitializeAsync());
            forced.Tick(0.19f);
            forced.ForceReleaseRoot();
            forced.Tick(4);
            Assert.Equal(new[] { 0.19f }, forcedRoot.Deltas);
        }

        [Fact]
        public void 帧泵_根取消即停_初始化未完成不驱动()
        {
            var gate = new UniTaskCompletionSource();
            var root = new TickRoot(UniTask.CompletedTask, gate.Task);
            var host = new ClientHost().CompositionRoot(root);
            var initializing = host.InitializeAsync();
            host.Tick(1);
            Assert.Empty(root.Deltas);
            gate.TrySetResult();
            Pump(initializing);
            host.RootScope.Cancel();
            host.Tick(2);
            Assert.Empty(root.Deltas);
            host.ForceReleaseRoot();
        }

        [Fact]
        public void 作用域_取消回调抛异常仍逆序释放_异常聚合且幂等()
        {
            var scope = new ClientScope("test");
            var boom = new InvalidOperationException("cancel failed");
            scope.Token.Register(() => throw boom);
            var trace = new List<string>();
            scope.Register(new Tracer(trace, "first"));
            scope.Register(new Tracer(trace, "second"));
            scope.Dispose();
            scope.Dispose();
            Assert.Equal(new[] { "release:second", "release:first" }, trace);
            Assert.Same(boom, Assert.IsType<AggregateException>(Assert.Single(scope.DisposeFailures)).InnerException);
            Assert.True(scope.IsDisposed);
            Assert.Equal(0, scope.OwnedCount);
        }

        private sealed class TickRoot : IClientCompositionRoot
        {
            private readonly UniTask _shutdown;
            private readonly UniTask _build;
            public readonly List<float> Deltas = new List<float>();
            public TickRoot(UniTask shutdown, UniTask build = default) { _shutdown = shutdown; _build = build; }
            public IReadOnlyList<string> Steps => Array.Empty<string>();
            public UniTask BuildAsync(ClientScope rootScope, CancellationToken ct) => _build;
            public UniTask WireAsync( CancellationToken ct) => UniTask.CompletedTask;
            public UniTask DisposeAsync(CancellationToken ct) => _shutdown;
            public void Tick(float delta) => Deltas.Add(delta);
            public void ForceDispose() { }
        }

        private sealed class Tracer : IDisposable
        {
            private readonly List<string> _trace;
            private readonly string _name;
            public Tracer(List<string> trace, string name) { _trace = trace; _name = name; }
            public void Dispose() => _trace.Add("release:" + _name);
        }

        private sealed class BoomDisposer : IDisposable
        {
            public void Dispose() => throw new InvalidOperationException("boom");
        }

        /// <summary>线性组合根测试夹具：指定阶段抛异常；其余阶段 no-op。</summary>
        private sealed class ThrowingLinearRoot : IClientCompositionRoot
        {
            private readonly Exception _failure;
            private readonly bool _failInBuild;
            public ThrowingLinearRoot(Exception failure, bool failInBuild) { _failure = failure; _failInBuild = failInBuild; }
            public IReadOnlyList<string> Steps => Array.Empty<string>();
            public UniTask BuildAsync(ClientScope rootScope, CancellationToken ct)
                => _failInBuild ? UniTask.FromException(_failure) : UniTask.CompletedTask;
            public UniTask WireAsync( CancellationToken ct) => UniTask.CompletedTask;
            public UniTask DisposeAsync(CancellationToken ct) => UniTask.CompletedTask;
            public void Tick(float delta) { }
            public void ForceDispose() { }
        }

        /// <summary>WireAsync 内取消令牌的线性组合根（守装配取消路径：不进运行态但仍密封装配面）。</summary>
        private sealed class CancellingWireRoot : IClientCompositionRoot
        {
            private readonly CancellationTokenSource _cts;
            public CancellingWireRoot(CancellationTokenSource cts) => _cts = cts;
            public IReadOnlyList<string> Steps => Array.Empty<string>();
            public UniTask BuildAsync(ClientScope rootScope, CancellationToken ct) => UniTask.CompletedTask;
            public async UniTask WireAsync( CancellationToken ct)
            {
                await UniTask.Yield();
                _cts.Cancel();
                _cts.Token.ThrowIfCancellationRequested();
            }
            public UniTask DisposeAsync(CancellationToken ct) => UniTask.CompletedTask;
            public void Tick(float delta) { }
            public void ForceDispose() { }
        }

        /// <summary>关闭期挂起在 gate 上的线性组合根（守并发第二调用等待首次完成）。</summary>
        private sealed class GatedLinearRoot : IClientCompositionRoot
        {
            private readonly UniTask _gate;
            public int DisposeCount;
            public GatedLinearRoot(UniTask gate) => _gate = gate;
            public IReadOnlyList<string> Steps => Array.Empty<string>();
            public UniTask BuildAsync(ClientScope rootScope, CancellationToken ct) => UniTask.CompletedTask;
            public UniTask WireAsync( CancellationToken ct) => UniTask.CompletedTask;
            public UniTask DisposeAsync(CancellationToken ct)
            {
                DisposeCount++;
                return _gate;
            }
            public void Tick(float delta) { }
            public void ForceDispose() { }
        }

        /// <summary>只计异步关闭次数的线性组合根。</summary>
        private sealed class CountingLinearRoot : IClientCompositionRoot
        {
            public int DisposeCount;
            public IReadOnlyList<string> Steps => Array.Empty<string>();
            public UniTask BuildAsync(ClientScope rootScope, CancellationToken ct) => UniTask.CompletedTask;
            public UniTask WireAsync( CancellationToken ct) => UniTask.CompletedTask;
            public UniTask DisposeAsync(CancellationToken ct)
            {
                DisposeCount++;
                return UniTask.CompletedTask;
            }
            public void Tick(float delta) { }
            public void ForceDispose() { }
        }
    }
}
