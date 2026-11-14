using System;
using System.Collections.Generic;
using System.Threading;
using Cysharp.Threading.Tasks;
using LiteFramework.Hosting.Abstractions;
using Xunit;

namespace LiteFramework.Tests
{
    /// <summary>
    /// 客户端宿主用例：守刷新钩子顺序/异常聚合、并发与幂等关闭、取消路径根释放、平台事件隔离、装配密封与静态清理。
    /// 段的注册序/拓扑序/逐段作用域随段归零删除；关闭编排改用线性组合根与组合根回调。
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
            Assert.True(host.IsAssemblySealed);
            Assert.True(host.Product<ServiceContainer>().IsSealed);
            Assert.NotNull(host.AssemblyReport);                 // 报告仍由装配账本产出（段序为空）
            Assert.Empty(host.AssemblyReport.SegmentOrder);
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

        // ---- 组合根窗口 / 取消路径 ----

        private sealed class SealedProbe { }

        [Fact]
        public void 组合根_窗口内可登记_密封后迟到登记拒绝()
        {
            SegmentContext composeWindow = null;
            var host = new ClientHost();
            host.ComposeRoot(context =>
            {
                composeWindow = context;
                context.Put(new SealedProbe());
                return UniTask.CompletedTask;
            });

            Pump(host.InitializeAsync());

            Assert.NotNull(composeWindow);
            Assert.Same(composeWindow.Services, host.Product<ServiceContainer>());
            Assert.True(host.IsAssemblySealed);
            var ex = Assert.Throws<InvalidOperationException>(() => composeWindow.Put(new SealedProbe()));
            Assert.Contains("装配窗口已关闭", ex.Message);
        }

        [Fact]
        public void 组合根失败_释放组合根作用域_原异常上抛并进入关闭终态()
        {
            var released = new List<string>();
            var boom = new InvalidOperationException("compose 失败");
            var host = new ClientHost();
            host.ComposeRoot(context =>
            {
                context.Scope.Register(new Tracer(released, "compose-resource"));
                throw boom;
            });

            var ex = Assert.Throws<InvalidOperationException>(() => Pump(host.InitializeAsync()));

            Assert.Same(boom, ex);
            Assert.Equal(new[] { "release:compose-resource" }, released.ToArray());
            Assert.Equal(HostState.Closed, host.State);
            Assert.True(host.RootScope.IsDisposed);
        }

        [Fact]
        public void 组合根取消_不进入运行态且装配面密封()
        {
            using var cts = new CancellationTokenSource();
            var host = new ClientHost();
            host.ComposeRoot(async context =>
            {
                await UniTask.Yield();
                cts.Cancel();
                cts.Token.ThrowIfCancellationRequested();
            });

            Assert.ThrowsAny<OperationCanceledException>(() => Pump(host.InitializeAsync(cts.Token)));
            Assert.Equal(HostState.Closed, host.State);
            Assert.NotEqual(HostState.Running, host.State);
            Assert.True(host.IsAssemblySealed);
        }

        [Fact]
        public void 关闭_取消令牌不跳过组合根异步关闭与根Scope释放()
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
                Pump(host.ShutdownAsync(cts.Token));             // 段循环已归零：取消只约束组合根，不再抛给退出路径
            }

            Assert.Equal(1, linearRoot.DisposeCount);
            Assert.True(root.IsDisposed, "关闭被取消也必须释放根 Scope");
            Assert.Equal(HostState.Closed, host.State);
        }

        [Fact]
        public void 关闭_组合根作用域先于根释放()
        {
            var released = new List<string>();
            var host = new ClientHost();
            host.ComposeRoot(context =>
            {
                context.Scope.Register(new Tracer(released, "compose"));
                return UniTask.CompletedTask;
            });

            Pump(host.InitializeAsync());
            host.RootScope.Register(new Tracer(released, "root"));
            Pump(host.ShutdownAsync());

            Assert.Equal(new[] { "release:compose", "release:root" }, released.ToArray());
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
            public UniTask BuildAsync(ClientContext context, CancellationToken ct)
                => _failInBuild ? UniTask.FromException(_failure) : UniTask.CompletedTask;
            public UniTask WireAsync(ClientContext context, CancellationToken ct) => UniTask.CompletedTask;
            public UniTask DisposeAsync(CancellationToken ct) => UniTask.CompletedTask;
            public void ForceDispose() { }
        }

        /// <summary>关闭期挂起在 gate 上的线性组合根（守并发第二调用等待首次完成）。</summary>
        private sealed class GatedLinearRoot : IClientCompositionRoot
        {
            private readonly UniTask _gate;
            public int DisposeCount;
            public GatedLinearRoot(UniTask gate) => _gate = gate;
            public IReadOnlyList<string> Steps => Array.Empty<string>();
            public UniTask BuildAsync(ClientContext context, CancellationToken ct) => UniTask.CompletedTask;
            public UniTask WireAsync(ClientContext context, CancellationToken ct) => UniTask.CompletedTask;
            public UniTask DisposeAsync(CancellationToken ct)
            {
                DisposeCount++;
                return _gate;
            }
            public void ForceDispose() { }
        }

        /// <summary>只计异步关闭次数的线性组合根。</summary>
        private sealed class CountingLinearRoot : IClientCompositionRoot
        {
            public int DisposeCount;
            public IReadOnlyList<string> Steps => Array.Empty<string>();
            public UniTask BuildAsync(ClientContext context, CancellationToken ct) => UniTask.CompletedTask;
            public UniTask WireAsync(ClientContext context, CancellationToken ct) => UniTask.CompletedTask;
            public UniTask DisposeAsync(CancellationToken ct)
            {
                DisposeCount++;
                return UniTask.CompletedTask;
            }
            public void ForceDispose() { }
        }
    }
}
