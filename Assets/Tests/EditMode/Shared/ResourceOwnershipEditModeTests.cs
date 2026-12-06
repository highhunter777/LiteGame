using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using Cysharp.Threading.Tasks;
using LiteFramework.Services.Content.Loading;
using LiteFramework.Services.Pool;
using LiteTesting.Unity;
using NUnit.Framework;
using UnityEngine;

namespace LiteGame.Tests.EditMode.Shared
{
    [Category("ClientSimplification")]
    public sealed class ResourceOwnershipEditModeTests : UnityTestBase
    {
        private sealed class FakeContent : IContentService
        {
            internal GameObject Prefab;
            internal readonly UniTaskCompletionSource<AssetLease<GameObject>> Pending = new UniTaskCompletionSource<AssetLease<GameObject>>();
            internal readonly UniTaskCompletionSource<AssetLease<GameObject>> NextPending = new UniTaskCompletionSource<AssetLease<GameObject>>();
            internal bool Hold, ThrowRelease;
            internal int Acquired, Released;
            public bool IsInitialized => true;
            public UniTask InitializeAsync(CancellationToken ct = default) => UniTask.CompletedTask;
            public IReadOnlyList<string> ListAssetPathsByTag(string tag) => Array.Empty<string>();
            public UniTask<AssetLease<T>> AcquireAsync<T>(string location, ContentGeneration generation = default, CancellationToken ct = default) where T : class
            {
                Acquired++;
                if (Hold) return Cast<T>(Acquired == 1 ? Pending.Task : NextPending.Task);
                return UniTask.FromResult(new AssetLease<T>(location, Prefab as T, _ => Release()));
            }
            private static async UniTask<AssetLease<T>> Cast<T>(UniTask<AssetLease<GameObject>> pending) where T : class
            {
                var lease = await pending;
                return new AssetLease<T>("late", lease.Asset as T, _ => lease.Dispose());
            }
            internal void Release() { Released++; if (ThrowRelease) throw new ApplicationException("lease release failure"); }
            public void Dispose() { }
            public UniTask ShutdownAsync(CancellationToken ct = default) => UniTask.CompletedTask;
        }

        [Test]
        public void PrefabCacheKeepsOneLeaseAndReleaseAllAttemptsEveryThrowingLease()
        {
            var content = new FakeContent { Prefab = Scope.CreateGameObject("prefab-cache"), ThrowRelease = true };
            var cache = new PrefabLeaseCache(content);
            Assert.AreSame(content.Prefab, cache.GetAsync("a").GetAwaiter().GetResult());
            Assert.AreSame(content.Prefab, cache.GetAsync("a").GetAwaiter().GetResult());
            cache.GetAsync("b").GetAwaiter().GetResult();
            Assert.AreEqual(2, content.Acquired);
            Assert.AreEqual(2, cache.HeldLocations);
            var error = Assert.Throws<AggregateException>(cache.ReleaseAll);
            Assert.AreEqual(2, error.Flatten().InnerExceptions.Count);
            Assert.AreEqual(2, content.Released);
            Assert.AreEqual(0, cache.HeldLocations);
            Assert.DoesNotThrow(cache.ReleaseAll);
            Assert.Throws<ObjectDisposedException>(() => cache.GetAsync("a").GetAwaiter().GetResult());
        }

        [Test]
        public void PrefabCacheLateAcquireAfterReleaseReturnsLeaseAndDoesNotPublishAsset()
        {
            var content = new FakeContent { Prefab = Scope.CreateGameObject("late-prefab"), Hold = true };
            var cache = new PrefabLeaseCache(content);
            var request = cache.GetAsync("late");
            cache.ReleaseAll();
            content.Pending.TrySetResult(new AssetLease<GameObject>("late", content.Prefab, _ => content.Release()));
            Assert.Throws<ObjectDisposedException>(() => request.GetAwaiter().GetResult());
            Assert.AreEqual(1, content.Released);
            Assert.AreEqual(0, cache.HeldLocations);
        }

        [Test]
        public void ConcurrentPrefabRequestsRetainOneLeaseAndReturnDuplicateBeforeReleaseAll()
        {
            var content = new FakeContent { Prefab = Scope.CreateGameObject("shared-prefab"), Hold = true };
            var cache = new PrefabLeaseCache(content);
            var first = cache.GetAsync("same");
            var second = cache.GetAsync("same");
            Assert.AreEqual(UniTaskStatus.Pending, first.Status);
            Assert.AreEqual(UniTaskStatus.Pending, second.Status);
            Assert.AreEqual(2, content.Acquired);
            content.Pending.TrySetResult(new AssetLease<GameObject>("same", content.Prefab, _ => content.Release()));
            content.NextPending.TrySetResult(new AssetLease<GameObject>("same", content.Prefab, _ => content.Release()));
            Assert.AreSame(first.GetAwaiter().GetResult(), second.GetAwaiter().GetResult());
            Assert.AreEqual(1, cache.HeldLocations);
            Assert.AreEqual(1, content.Released, "racing duplicate is returned immediately");
            cache.ReleaseAll();
            Assert.AreEqual(2, content.Released);
        }
    }
}
