using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Cysharp.Threading.Tasks;
using LiteFramework.Hosting.Abstractions;
using Xunit;

namespace LiteFramework.Tests
{
    public sealed class ClientCompositionTests
    {
        private interface IProduct { }
        private sealed class Product : IProduct, IDisposable
        {
            public int DisposeCount;
            public void Dispose() => DisposeCount++;
        }

        private sealed class ThrowingDisposer : IDisposable
        {
            public void Dispose() => throw new InvalidOperationException("service dispose failed");
        }

        [Fact]
        public void ContextAndRootContainerExposeSameProductsAndAliases()
        {
            using var root = new ClientScope("Root");
            var context = new ClientContext(root);
            var product = new Product();
            context.Put(product);
            context.Put<IProduct>(product);
            context.Put(product);
            Assert.Same(product, context.Require<Product>());
            Assert.Same(product, context.Services.Resolve<IProduct>());
            Assert.Same(context.Services, context.Require<ServiceContainer>());
            Assert.Same(root, context.Require<ClientScope>());
        }

        [Fact]
        public void ProductConflictNullAndWritesAfterSealFailExplicitly()
        {
            using var root = new ClientScope("Root");
            var context = new ClientContext(root);
            var product = new Product();
            context.Put(product);
            Assert.Throws<InvalidOperationException>(() => context.Put(new Product()));
            Assert.Throws<ArgumentNullException>(() => context.Put<Product>(null));
            context.Services.Seal();
            Assert.Throws<InvalidOperationException>(() => context.Put(product));
            Assert.Same(product, context.Require<Product>());
        }

        [Fact]
        public void MissingProductCanBeOptionalButRequireFails()
        {
            using var root = new ClientScope("Root");
            var context = new ClientContext(root);
            Assert.Null(context.Get<IProduct>());
            Assert.Throws<InvalidOperationException>(() => context.Require<IProduct>());
        }

        [Fact]
        public void DirectContainerRegistrationIsVisibleToLaterModules()
        {
            using var root = new ClientScope("Root");
            var context = new ClientContext(root);
            var product = new Product();
            context.Services.RegisterInstance<IProduct>(product);
            Assert.Same(product, context.Require<IProduct>());
            root.Dispose();
            Assert.Equal(0, product.DisposeCount);
            Assert.Throws<ObjectDisposedException>(() => context.Get<IProduct>());
        }

        [Fact]
        public async Task HostSealsSingleSourceAndReleasesOwnedProductsOnShutdown()
        {
            var product = new Product();
            var host = new ClientHost();
            SegmentContext composeWindow = null;
            host.ComposeRoot(context =>
            {
                composeWindow = context;
                context.Put(product);
                context.Put<IProduct>(product);
                return UniTask.CompletedTask;
            });

            await host.InitializeAsync();

            Assert.Same(product, host.Product<IProduct>());
            Assert.Same(composeWindow.Services, host.Product<ServiceContainer>());
            Assert.True(composeWindow.Services.IsSealed);

            await host.ShutdownAsync();
            Assert.Equal(0, product.DisposeCount);                   // Borrowed：容器不拥有
            Assert.True(composeWindow.Services.IsDisposed);
        }

        [Fact]
        public async Task BuildFailureRollsBackRootAndOwnedServices()
        {
            var product = new Product();
            var host = new ClientHost();
            host.CompositionRoot(new FailingBuildRoot(ctx =>
                ctx.Services.RegisterInstance(product, ServiceOwnership.ContainerOwned)));

            await Assert.ThrowsAsync<InvalidOperationException>(async () => await host.InitializeAsync());

            Assert.Equal(1, product.DisposeCount);
            Assert.True(host.RootScope.IsDisposed);
            Assert.Equal(HostState.Closed, host.State);
        }

        [Fact]
        public async Task ServiceReleaseErrorsReachHostDiagnosticsOnce()
        {
            var product = new Product();
            var host = new ClientHost();
            host.CompositionRoot(new FailingBuildRoot(ctx =>
            {
                ctx.Services.RegisterInstance(product, ServiceOwnership.ContainerOwned);
                ctx.Services.RegisterInstance(new ThrowingDisposer(), ServiceOwnership.ContainerOwned);
            }, fail: false));

            await host.InitializeAsync();
            await host.ShutdownAsync();
            await host.ShutdownAsync();

            Assert.Equal(1, product.DisposeCount);
            Assert.Single(host.ShutdownFailures);
            Assert.Contains("service dispose failed", host.ShutdownFailures[0].Message);
        }

        /// <summary>线性组合根夹具：在 BuildAsync 内登记服务；可选抛异常触发失败回滚。</summary>
        private sealed class FailingBuildRoot : IClientCompositionRoot
        {
            private readonly Action<ClientContext> _build;
            private readonly bool _fail;
            public FailingBuildRoot(Action<ClientContext> build, bool fail = true) { _build = build; _fail = fail; }
            public IReadOnlyList<string> Steps => Array.Empty<string>();
            public UniTask BuildAsync(ClientContext context, CancellationToken ct)
            {
                _build(context);
                return _fail
                    ? UniTask.FromException(new InvalidOperationException("init failed"))
                    : UniTask.CompletedTask;
            }
            public UniTask WireAsync(ClientContext context, CancellationToken ct) => UniTask.CompletedTask;
            public UniTask DisposeAsync(CancellationToken ct) => UniTask.CompletedTask;
            public void ForceDispose() { }
        }
    }
}
