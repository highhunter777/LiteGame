#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using Cysharp.Threading.Tasks;
using LiteFramework.Adapters.Newtonsoft;
using LiteFramework.Adapters.Unity.IO;
using LiteFramework.Adapters.YooAsset;
using LiteFramework.Core.IO;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace LiteGame.Tests.UI.PlayMode
{
    [Category("Contract")]
    public sealed class YooAssetContentServicePlayModeTests
    {
        private const string CollectedPrefab = "Assets/ShareResource/UI/Screens/Tmp_Dialog.prefab";
        private readonly List<YooAssetContentService> _services = new List<YooAssetContentService>();
        private YooAsset.ResourcePackage _externalPackage;

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            yield return TestContent.ShutdownAsync().ToCoroutine();
            if (YooAsset.YooAssets.IsInitialized)
                Assert.IsFalse(YooAsset.YooAssets.TryGetPackage(YooAssetContentService.DefaultPackageName, out _),
                    "Another owner still has the package after shutting down TestContent");
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            try
            {
                for (int i = _services.Count - 1; i >= 0; i--)
                {
                    var service = _services[i];
                    if (service.IsInitialized)
                        yield return service.ShutdownAsync().ToCoroutine();
                }
                if (_externalPackage != null && YooAsset.YooAssets.IsInitialized
                    && YooAsset.YooAssets.TryGetPackage(YooAssetContentService.DefaultPackageName, out var registered)
                    && ReferenceEquals(registered, _externalPackage))
                {
                    yield return _externalPackage.DestroyPackageAsync();
                    YooAsset.YooAssets.RemovePackage(YooAssetContentService.DefaultPackageName);
                }
            }
            finally
            {
                foreach (var service in _services) service.Dispose();
                _services.Clear();
                _externalPackage = null;
            }
        }
        [UnityEngine.TestTools.UnityTest]
        public System.Collections.IEnumerator OwnedPackage_RestartAcquire_ConcurrentShutdownDispose_ThenNewOwner()
        {
            var content = NewContent();
            yield return content.InitializeAsync().ToCoroutine();
            Assert.IsTrue(content.IsInitialized);
            yield return content.ShutdownAsync().ToCoroutine();
            Assert.IsFalse(content.IsInitialized);
            yield return content.InitializeAsync().ToCoroutine();
            var load = content.AcquireAsync<GameObject>(CollectedPrefab);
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
            var package = _externalPackage = YooAsset.YooAssets.CreatePackage(YooAssetContentService.DefaultPackageName);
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
                var load = adopted.AcquireAsync<GameObject>(CollectedPrefab);
                yield return load.ToCoroutine(lease => { Assert.IsNotNull(lease.Asset); lease.Dispose(); });
                yield return adopted.ShutdownAsync().ToCoroutine();
                adopted.Dispose();
                Assert.IsTrue(package.PackageValid, "non-owner disposal must preserve external package readability");
            }
            finally { content.Dispose(); }
        }

        [UnityEngine.TestTools.UnityTest]
        public System.Collections.IEnumerator GlobalDestroyBeforeOldServiceReleasePreservesSameNameReplacement()
        {
            var old = NewContent();
            try
            {
                yield return old.InitializeAsync().ToCoroutine();
                YooAsset.YooAssets.Destroy();
                yield return null;
                YooAsset.YooAssets.Initialize();
                var replacement = YooAsset.YooAssets.CreatePackage(YooAssetContentService.DefaultPackageName);
                yield return old.ShutdownAsync().ToCoroutine();
                old.Dispose();
                Assert.IsTrue(YooAsset.YooAssets.TryGetPackage(YooAssetContentService.DefaultPackageName, out var kept));
                Assert.AreSame(replacement, kept, "旧服务不能移除同名新包");
                Assert.IsFalse(old.IsInitialized);
                yield return replacement.DestroyPackageAsync();
                YooAsset.YooAssets.RemovePackage(YooAssetContentService.DefaultPackageName);
            }
            finally { old.Dispose(); YooAsset.YooAssets.Destroy(); }
        }

        [UnityEngine.TestTools.UnityTest]
        public System.Collections.IEnumerator GlobalDestroyDuringRetirementDoesNotRetryDeadScheduler()
        {
            var old = NewContent();
            YooAssetContentService next = null;
            try
            {
                yield return old.InitializeAsync().ToCoroutine();
                var closing = old.ShutdownAsync();
                YooAsset.YooAssets.Destroy();
                yield return closing.ToCoroutine();
                old.Dispose();
                Assert.IsFalse(YooAsset.YooAssets.IsInitialized);
                yield return null;
                next = NewContent();
                yield return next.InitializeAsync().ToCoroutine();
                Assert.IsTrue(next.IsInitialized);
                yield return next.ShutdownAsync().ToCoroutine();
            }
            finally { old.Dispose(); next?.Dispose(); YooAsset.YooAssets.Destroy(); }
        }

        [UnityEngine.TestTools.UnityTest]
        public System.Collections.IEnumerator RuntimeSchedulerFailureIsReportedAndRetryRetainsOwnership()
        {
            var content = NewContent();
            try
            {
                yield return content.InitializeAsync().ToCoroutine();
                var package = YooAsset.YooAssets.GetPackage(YooAssetContentService.DefaultPackageName);
                var scheduler = typeof(YooAsset.YooAssets).Assembly.GetType("YooAsset.AsyncOperationSystem", true);
                var initialized = scheduler.GetField("_isInitialized", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static);
                Exception observed = null;
                try
                {
                    initialized.SetValue(null, false);
                    var closing = content.ShutdownAsync();
                    Assert.IsTrue(closing.GetAwaiter().IsCompleted);
                    try { closing.GetAwaiter().GetResult(); }
                    catch (Exception error) { observed = error; }
                }
                finally { initialized.SetValue(null, true); }
                Assert.IsNotNull(observed, "运行期同包仍登记时，调度器失败必须上报");
                StringAssert.Contains("not initialized", observed.Message);
                Assert.AreSame(package, YooAsset.YooAssets.GetPackage(YooAssetContentService.DefaultPackageName));
                yield return content.ShutdownAsync().ToCoroutine();
                Assert.IsFalse(YooAsset.YooAssets.TryGetPackage(YooAssetContentService.DefaultPackageName, out _));
                yield return content.InitializeAsync().ToCoroutine();
                Assert.IsTrue(content.IsInitialized);
                yield return content.ShutdownAsync().ToCoroutine();
            }
            finally { content.Dispose(); YooAsset.YooAssets.Destroy(); }
        }

        private YooAssetContentService NewContent()
        {
            var service = new YooAssetContentService(new FileSystem(new UnityPathProvider(), new NewtonsoftJsonSerializer()));
            _services.Add(service);
            return service;
        }

    }
}
#endif
