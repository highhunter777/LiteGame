using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Cysharp.Threading.Tasks;
using LiteFramework.Hosting.Lifecycle;
using Xunit;
using LiteFramework.Core.Scope;


namespace LiteFramework.Tests
{
    public sealed class ClientCompositionTests
    {
        [Theory]
        [InlineData(false, false, false)]
        [InlineData(false, true, false)]
        [InlineData(true, false, false)]
        [InlineData(true, true, false)]
        [InlineData(false, false, true)]
        [InlineData(true, false, true)]
        public async Task SuspendedInitializationCannotReviveAfterShutdownOrCancellation(bool wire, bool force, bool external)
        {
            using var cts = new CancellationTokenSource();
            var root = new SuspendedRoot(wire);
            var host = new ClientHost().CompositionRoot(root);
            var pending = host.InitializeAsync(cts.Token);
            Assert.Equal(HostState.Initializing, host.State);
            Assert.Same(host.RootScope, root.Scope);
            if (external) cts.Cancel();
            else if (force) host.ForceReleaseRoot();
            else await host.ShutdownAsync();
            root.Gate.TrySetResult();
            await Assert.ThrowsAnyAsync<OperationCanceledException>(async () => await pending);
            Assert.Equal(HostState.Closed, host.State);
            Assert.Null(host.AssemblyReport);
            Assert.True(root.Scope.IsDisposed);
            Assert.Equal(1, root.Resource.DisposeCount);
            Assert.Equal(wire ? 1 : 0, root.WireCount);
            host.ForceReleaseRoot();
            await host.ShutdownAsync();
            Assert.Equal(1, root.Resource.DisposeCount);
        }

        [Fact]
        public async Task BuildFailurePreservesOriginalExceptionAndReleasesScopeResource()
        {
            var boom = new InvalidOperationException("build failed");
            var root = new SuspendedRoot(false) { Failure = boom };
            root.Gate.TrySetResult();
            var host = new ClientHost().CompositionRoot(root);
            Assert.Same(boom, await Assert.ThrowsAsync<InvalidOperationException>(async () => await host.InitializeAsync()));
            Assert.Equal(1, root.Resource.DisposeCount);
            Assert.Equal(HostState.Closed, host.State);
            Assert.Null(host.AssemblyReport);
        }

        [Fact]
        public async Task LateFlushAfterForceDoesNotStartAsyncRootReleaseAndReportsScopeFailureOnce()
        {
            var gate = new UniTaskCompletionSource();
            var root = new SuspendedRoot(false);
            root.Gate.TrySetResult();
            var host = new ClientHost().CompositionRoot(root).AddPreShutdownFlush("pending", _ => gate.Task);
            await host.InitializeAsync();
            host.RootScope.Register(new ThrowingDisposer());
            var first = host.ShutdownAsync();
            var second = host.ShutdownAsync();
            Assert.False(second.Status.IsCompleted());
            host.ForceReleaseRoot();
            await second;
            Assert.Equal(0, root.DisposeCount);
            Assert.Equal(1, root.ForceCount);
            Assert.Single(host.ShutdownFailures);
            gate.TrySetResult();
            await first;
            await host.ShutdownAsync();
            host.ForceReleaseRoot();
            Assert.Equal(0, root.DisposeCount);
            Assert.Equal(1, root.ForceCount);
            Assert.Single(host.ShutdownFailures);
            Assert.Equal("service dispose failed", host.ShutdownFailures[0].Message);
        }

        private sealed class Product : IDisposable
        {
            public int DisposeCount;
            public void Dispose() => DisposeCount++;
        }
        private sealed class ThrowingDisposer : IDisposable
        {
            public void Dispose() => throw new InvalidOperationException("service dispose failed");
        }
        private sealed class SuspendedRoot : IClientCompositionRoot
        {
            private readonly bool _wire;
            public readonly UniTaskCompletionSource Gate = new UniTaskCompletionSource();
            public readonly Product Resource = new Product();
            public ClientScope Scope;
            public Exception Failure;
            public int WireCount;
            public int DisposeCount;
            public int ForceCount;
            public SuspendedRoot(bool wire) => _wire = wire;
            public IReadOnlyList<string> Steps => new[] { "Build", "Wire" };
            public async UniTask BuildAsync(ClientScope scope, CancellationToken ct)
            {
                Scope = scope;
                Scope.Register(Resource);
                if (!_wire) await Gate.Task;
                if (Failure != null) throw Failure;
            }
            public async UniTask WireAsync(CancellationToken ct) { WireCount++; if (_wire) await Gate.Task; }
            public UniTask DisposeAsync(CancellationToken ct) { DisposeCount++; return UniTask.CompletedTask; }
            public void Tick(float delta) { }
            public void ForceDispose() => ForceCount++;
        }
    }
}
