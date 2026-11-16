#if UNITY_EDITOR
using System;
using Cysharp.Threading.Tasks;
using LiteFramework.Adapters.Newtonsoft;
using LiteFramework.Adapters.Unity.IO;
using LiteFramework.Adapters.YooAsset;
using LiteFramework.Core.IO;
using NUnit.Framework;
using UnityEngine;

namespace LiteGame.Tests.UI.PlayMode
{
    public sealed class YooAssetContentServicePlayModeTests
    {
        [UnityEngine.TestTools.UnityTest]
        public System.Collections.IEnumerator OwnedPackage_RestartAcquire_ConcurrentShutdownDispose_ThenNewOwner()
        {
            var content = NewContent();
            yield return content.InitializeAsync().ToCoroutine();
            Assert.IsTrue(content.IsInitialized);
            yield return content.ShutdownAsync().ToCoroutine();
            Assert.IsFalse(content.IsInitialized);
            yield return content.InitializeAsync().ToCoroutine();
            var load = content.AcquireAsync<GameObject>(LiteGame.Battle.View.BattleViewPaths.DefaultEntityPrefab);
            yield return load.ToCoroutine(lease => { Assert.IsNotNull(lease.Asset); lease.Dispose(); });
            var stop = content.ShutdownAsync();
            content.Dispose();
            yield return stop.ToCoroutine();
            Assert.Throws<ObjectDisposedException>(() => content.InitializeAsync().GetAwaiter().GetResult());
            Assert.Throws<ObjectDisposedException>(() => content.ShutdownAsync().GetAwaiter().GetResult());
            Assert.Throws<ObjectDisposedException>(() => content.AcquireAsync<GameObject>("anything").GetAwaiter().GetResult());
            var next = NewContent();
            try
            {
                yield return next.InitializeAsync().ToCoroutine();
                Assert.IsTrue(next.IsInitialized);
                Assert.IsFalse(content.IsInitialized);
                yield return next.ShutdownAsync().ToCoroutine();
            }
            finally { next.Dispose(); }
        }

        [UnityEngine.TestTools.UnityTest]
        public System.Collections.IEnumerator ExternalUninitializedPackage_RejectCandidateWithoutMutation_AndOwnerCanInitialize()
        {
            if (!YooAsset.YooAssets.IsInitialized) YooAsset.YooAssets.Initialize();
            Assert.IsFalse(YooAsset.YooAssets.TryGetPackage(YooAssetContentService.DefaultPackageName, out _), "fixture requires no preexisting package");
            var package = YooAsset.YooAssets.CreatePackage(YooAssetContentService.DefaultPackageName);
            var content = NewContent();
            var candidate = new LiteFramework.Services.Content.Release.ReleaseManifest { ReleaseId = "external-test" };
            try
            {
                Assert.AreEqual(YooAsset.EOperationStatus.None, package.InitializeStatus);
                Assert.Throws<InvalidOperationException>(() => content.InitializeCandidateAsync(candidate, "test-candidate").GetAwaiter().GetResult());
                Assert.AreEqual(YooAsset.EOperationStatus.None, package.InitializeStatus);
                yield return content.ShutdownAsync().ToCoroutine();
                content.Dispose();
                Assert.IsTrue(YooAsset.YooAssets.TryGetPackage(YooAssetContentService.DefaultPackageName, out var kept));
                Assert.AreSame(package, kept);
                var build = YooAsset.EditorSimulateBuildInvoker.Build(YooAssetContentService.DefaultPackageName, (int)YooAsset.EBundleType.VirtualAssetBundle);
                var options = new YooAsset.EditorSimulateModeOptions
                {
                    EditorFileSystemParameters = YooAsset.FileSystemParameters.CreateDefaultEditorFileSystemParameters(build.PackageRootDirectory)
                };
                var initialization = package.InitializePackageAsync(options);
                yield return initialization;
                Assert.AreEqual(YooAsset.EOperationStatus.Succeeded, initialization.Status);
                var version = package.RequestPackageVersionAsync(); yield return version;
                var manifest = package.LoadPackageManifestAsync(new YooAsset.LoadPackageManifestOptions(version.PackageVersion, 60));
                yield return manifest;
                Assert.AreEqual(YooAsset.EOperationStatus.Succeeded, manifest.Status);
                var adopted = NewContent();
                yield return adopted.InitializeAsync().ToCoroutine();
                var load = adopted.AcquireAsync<GameObject>(LiteGame.Battle.View.BattleViewPaths.DefaultEntityPrefab);
                yield return load.ToCoroutine(lease => { Assert.IsNotNull(lease.Asset); lease.Dispose(); });
                yield return adopted.ShutdownAsync().ToCoroutine();
                adopted.Dispose();
                Assert.IsTrue(package.PackageValid, "non-owner disposal must preserve external package readability");
            }
            finally { content.Dispose(); }
            yield return package.DestroyPackageAsync();
            YooAsset.YooAssets.RemovePackage(YooAssetContentService.DefaultPackageName);
        }

        private static YooAssetContentService NewContent()
            => new YooAssetContentService(new FileSystem(new UnityPathProvider(), new NewtonsoftJsonSerializer()));

    }
}
#endif
