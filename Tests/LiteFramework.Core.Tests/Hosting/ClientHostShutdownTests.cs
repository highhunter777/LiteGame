using System;
using System.Collections.Generic;
using System.Threading;
using Cysharp.Threading.Tasks;
using LiteFramework.Hosting.Abstractions;
using Xunit;

namespace LiteFramework.Tests
{
    [Collection("CoreStatic")]
    public sealed class ClientHostShutdownTests
    {
        private sealed class FlagResource : IDisposable
        {
            public bool Disposed;
            public void Dispose() => Disposed = true;
        }

        private static void Pump(UniTask task)
        {
            var awaiter = task.GetAwaiter();
            while (!awaiter.IsCompleted) { }
            awaiter.GetResult();
        }

        [Fact]
        public void 优雅关闭_线性组合根异步关闭完成_不触发强制释放()
        {
            var host = new ClientHost();
            var linearRoot = new ObservedLinearRoot();
            host.CompositionRoot(linearRoot);

            Pump(host.InitializeAsync());
            Pump(host.ShutdownAsync());

            Assert.Equal(1, linearRoot.DisposeCount);
            Assert.False(linearRoot.ForceDisposed, "正常完成异步关闭后不得再走强制路径");
            Assert.Equal(HostState.Closed, host.State);
            Assert.Empty(host.ShutdownFailures);
        }

        [Fact]
        public void 强制释放_释放组合根与根Scope_跳过异步关闭()
        {
            var host = new ClientHost();
            var compose = new FlagResource();
            var root = new FlagResource();
            var linearRoot = new ObservedLinearRoot();
            host.ComposeRoot(context =>
            {
                context.Scope.Register(compose);
                return UniTask.CompletedTask;
            });
            host.CompositionRoot(linearRoot);

            Pump(host.InitializeAsync());
            host.RootScope.Register(root);
            host.ForceReleaseRoot();

            Assert.True(compose.Disposed, "组合根 Scope 资源必须释放");
            Assert.True(root.Disposed, "根 Scope 资源必须释放");
            Assert.Equal(0, linearRoot.DisposeCount);              // 强制路径不跑优雅关闭
            Assert.True(linearRoot.ForceDisposed);
            Assert.Equal(HostState.Closed, host.State);
            Assert.Empty(host.ShutdownFailures);
        }

        [Fact]
        public void 强制释放后_再调Shutdown_立即返回不重复()
        {
            var host = new ClientHost();
            var linearRoot = new ObservedLinearRoot();
            host.CompositionRoot(linearRoot);
            Pump(host.InitializeAsync());
            host.ForceReleaseRoot();

            Pump(host.ShutdownAsync());                           // 已强制收尾：等待已完成的信号
            Assert.Equal(HostState.Closed, host.State);
            Assert.Equal(1, linearRoot.ForceDisposedCount);       // 幂等：不再重复释放
            Assert.Equal(0, linearRoot.DisposeCount);
        }

        [Fact]
        public void 平台订阅者异常_进PlatformFailures_不污染ShutdownFailures()
        {
            var host = new ClientHost();
            host.SubscribePause(_ => throw new InvalidOperationException("平台订阅者故障"));

            host.RaiseApplicationPause(true);

            Assert.Single(host.PlatformFailures);
            Assert.Empty(host.ShutdownFailures);
        }

        /// <summary>记录优雅关闭与强制关闭调用次数的线性组合根夹具。</summary>
        private sealed class ObservedLinearRoot : IClientCompositionRoot
        {
            public int DisposeCount;
            public int ForceDisposedCount;
            public bool ForceDisposed => ForceDisposedCount > 0;
            public IReadOnlyList<string> Steps => Array.Empty<string>();
            public UniTask BuildAsync(ClientContext context, CancellationToken ct) => UniTask.CompletedTask;
            public UniTask WireAsync(ClientContext context, CancellationToken ct) => UniTask.CompletedTask;
            public UniTask DisposeAsync(CancellationToken ct)
            {
                DisposeCount++;
                return UniTask.CompletedTask;
            }
            public void ForceDispose() => ForceDisposedCount++;
        }
    }
}
