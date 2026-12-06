using System;
using System.Collections.Generic;
using System.Threading;
using Cysharp.Threading.Tasks;
using LiteFramework.Adapters.Unity;
using LiteFramework.Services.IO;
using LiteFramework.Core.Logging;
using LiteFramework.Services.Content.Loading;
using UnityEngine.SceneManagement;
using YooAsset;

namespace LiteFramework.Adapters.YooAsset
{
    /// <summary>YooAsset 远端 CDN 配置（空 URL = 离线/编辑器模拟模式）。</summary>
    public readonly struct YooAssetRemoteOptions
    {
        public readonly string BaseUrl;
        public readonly string FallbackUrl;
        public readonly int TimeoutSeconds;

        public bool HasCdn => !string.IsNullOrEmpty(BaseUrl);

        public YooAssetRemoteOptions(string baseUrl, string fallbackUrl = null, int timeoutSeconds = 30)
        {
            BaseUrl = baseUrl?.TrimEnd('/') ?? string.Empty;
            FallbackUrl = fallbackUrl?.TrimEnd('/') ?? string.Empty;
            TimeoutSeconds = timeoutSeconds > 0 ? timeoutSeconds : 30;
        }
    }

    /// <summary>
    /// IContentService 的 YooAsset 适配器：原生支持 EditorSimulate / OfflinePlayMode / HostPlayMode（联机热更 + 离线回落），
    /// 通过 SharedLoadCoordinator 管理引用计数与 AssetLease，零静态可变状态。
    /// </summary>
    public sealed class YooAssetContentService : IContentService, IContentLocationCatalog, IContentCacheMaintenance
    {
        public const string DefaultPackageName = "DefaultPackage";

        private readonly struct LoadKey : IEquatable<LoadKey>
        {
            public readonly ContentGeneration Generation;
            public readonly string Location;
            public readonly Type Type;

            public LoadKey(ContentGeneration generation, string location, Type type)
            {
                Generation = generation;
                Location = location;
                Type = type;
            }

            public bool Equals(LoadKey other)
                => Generation.Equals(other.Generation)
                   && string.Equals(Location, other.Location, StringComparison.Ordinal)
                   && Type == other.Type;

            public override bool Equals(object obj) => obj is LoadKey other && Equals(other);

            public override int GetHashCode()
                => Generation.GetHashCode()
                   ^ (Location == null ? 0 : StringComparer.Ordinal.GetHashCode(Location))
                   ^ (Type == null ? 0 : Type.GetHashCode());

            public override string ToString() => $"{Generation}|{Location}|{Type?.Name}";
        }

        private sealed class CdnRemoteService : IRemoteService
        {
            private readonly string _primary;
            private readonly string _fallback;

            public CdnRemoteService(string primary, string fallback)
            {
                _primary = primary;
                _fallback = fallback;
            }

            public IReadOnlyList<string> GetRemoteUrls(string fileName)
            {
                string primaryUrl = $"{_primary}/{fileName}";
                return string.IsNullOrEmpty(_fallback)
                    ? new[] { primaryUrl }
                    : new[] { primaryUrl, $"{_fallback}/{fileName}" };
            }
        }

        private readonly CancellationToken _applicationExitToken;
        private SharedLoadCoordinator<LoadKey, AssetHandle> _loads;
        private ResourcePackage _package;
        private bool _ownsPackage;
        private bool _disposed;
        private int _transitioning;
        private int _initialized;
        private ContentGeneration _generation = ContentGeneration.Default;
        private string _packageVersion = string.Empty;

        public bool IsInitialized => Volatile.Read(ref _initialized) == 1;
        public ContentGeneration CurrentGeneration => _generation;
        public string PackageVersion => _packageVersion;
        public int LiveEntries => _loads.LiveEntryCount;

        public YooAssetContentService(IFileStore files = null)
        {
            _applicationExitToken = UnityEngine.Application.isPlaying
                ? UnityEngine.Application.exitCancellationToken : default;
            _loads = new SharedLoadCoordinator<LoadKey, AssetHandle>(LoadHandleAsync, UnloadHandle);
        }

        public UniTask InitializeAsync(CancellationToken ct = default)
            => InitializeAsync(default, ct);

        /// <summary>按运行形态初始化 YooAsset（Editor 模拟 / 离线内置 / HostPlayMode 联机热更并带离线回落）。</summary>
        public async UniTask InitializeAsync(YooAssetRemoteOptions remote, CancellationToken ct = default)
        {
            ThrowIfDisposed();
            if (IsInitialized) return;
            if (Interlocked.Exchange(ref _transitioning, 1) != 0)
                throw new InvalidOperationException("内容运行时正在切换");

            try
            {
                ct.ThrowIfCancellationRequested();
                ThrowIfDisposed();

                if (remote.HasCdn && !UnityEngine.Application.isEditor)
                {
                    try
                    {
                        await InitializePackageAsync(remote, useHostMode: true, ct);
                    }
                    catch (Exception ex) when (!ct.IsCancellationRequested && !_disposed)
                    {
                        Log.Warning($"CDN 热更不可达（{ex.Message}），回落离线内置资源包", LogTag.Content);
                        await DestroyOwnedPackageAsync();
                        await InitializePackageAsync(default, useHostMode: false, ct);
                    }
                }
                else
                {
                    await InitializePackageAsync(default, useHostMode: false, ct);
                }

                ct.ThrowIfCancellationRequested();
                ThrowIfDisposed();
                _packageVersion = _package?.GetPackageVersion() ?? string.Empty;
                _generation = string.IsNullOrEmpty(_packageVersion)
                    ? ContentGeneration.Default
                    : new ContentGeneration(_packageVersion, 1);
                Interlocked.Exchange(ref _initialized, 1);
            }
            catch (Exception failure)
            {
                Interlocked.Exchange(ref _initialized, 0);
                List<Exception> cleanup = null;
                try { _loads.Dispose(); }
                catch (Exception error) { (cleanup ??= new List<Exception>()).Add(error); }
                try { await DestroyOwnedPackageAsync(); }
                catch (Exception error) { (cleanup ??= new List<Exception>()).Add(error); }
                if (!_disposed) _loads = new SharedLoadCoordinator<LoadKey, AssetHandle>(LoadHandleAsync, UnloadHandle);
                if (cleanup != null)
                {
                    cleanup.Insert(0, failure);
                    throw new AggregateException("内容初始化失败且资源清理失败", cleanup).Flatten();
                }
                throw;
            }
            finally
            {
                Interlocked.Exchange(ref _transitioning, 0);
            }
        }

        private async UniTask InitializePackageAsync(YooAssetRemoteOptions remote, bool useHostMode, CancellationToken ct)
        {
            if (!YooAssets.IsInitialized) YooAssets.Initialize();
            if (!YooAssets.TryGetPackage(DefaultPackageName, out ResourcePackage package))
            {
                package = YooAssets.CreatePackage(DefaultPackageName);
                _ownsPackage = true;
            }
            _package = package;

            if (package.InitializeStatus == EOperationStatus.Processing)
                await UniTask.WaitUntil(() => package.InitializeStatus != EOperationStatus.Processing, cancellationToken: ct);

            if (package.PackageValid)
            {
                UnityEngine.Debug.Log($"[Asset] ready package={DefaultPackageName} version={package.GetPackageVersion()} mode=reused");
                return;
            }

            InitializePackageOptions initOptions;
            string modeName;
#if UNITY_EDITOR
            if (!useHostMode)
            {
                PackageBuildResult simulateResult =
                    EditorSimulateBuildInvoker.Build(DefaultPackageName, (int)EBundleType.VirtualAssetBundle);
                initOptions = new EditorSimulateModeOptions
                {
                    EditorFileSystemParameters =
                        FileSystemParameters.CreateDefaultEditorFileSystemParameters(simulateResult.PackageRootDirectory),
                };
                modeName = "editor-simulate";
            }
            else
#endif
            if (useHostMode)
            {
                var remoteService = new CdnRemoteService(remote.BaseUrl, remote.FallbackUrl);
                initOptions = new HostPlayModeOptions
                {
                    BuiltinFileSystemParameters = FileSystemParameters.CreateDefaultBuiltinFileSystemParameters(),
                    CacheFileSystemParameters = FileSystemParameters.CreateDefaultSandboxFileSystemParameters(remoteService),
                };
                modeName = "host";
            }
            else
            {
                initOptions = new OfflinePlayModeOptions
                {
                    BuiltinFileSystemParameters = FileSystemParameters.CreateDefaultBuiltinFileSystemParameters(),
                };
                modeName = "offline";
            }

            await package.InitializePackageAsync(initOptions).AsUniTask(ct);
            ct.ThrowIfCancellationRequested();
            ThrowIfDisposed();

            RequestPackageVersionOperation versionOp = package.RequestPackageVersionAsync();
            await versionOp.AsUniTask(ct);
            ct.ThrowIfCancellationRequested();
            ThrowIfDisposed();

            int timeout = remote.HasCdn ? remote.TimeoutSeconds : 60;
            LoadPackageManifestOperation manifestOp = package.LoadPackageManifestAsync(
                new LoadPackageManifestOptions(versionOp.PackageVersion, timeout));
            await manifestOp.AsUniTask(ct);
            ct.ThrowIfCancellationRequested();
            ThrowIfDisposed();

            if (useHostMode)
            {
                ResourceDownloaderOperation downloader = package.CreateResourceDownloader(
                    new ResourceDownloaderOptions(maximumConcurrency: 10, retryCount: 3));
                if (downloader.TotalDownloadCount > 0)
                {
                    Log.Info($"开始原生热更下载：{downloader.TotalDownloadCount} 个包（{downloader.TotalDownloadBytes} bytes）", LogTag.Content);
                    downloader.StartDownload();
                    await downloader.AsUniTask(ct);
                    ct.ThrowIfCancellationRequested();
                    ThrowIfDisposed();
                }
            }

            UnityEngine.Debug.Log($"[Asset] ready package={DefaultPackageName} version={package.GetPackageVersion()} mode={modeName}");
        }

        public async UniTask<bool> ClearCacheAsync(CancellationToken ct = default)
        {
            if (_disposed) return false;
            ResourcePackage package = _package;
            if (package == null || !package.PackageValid) return false;
            try
            {
                await package.ClearCacheAsync(new ClearCacheOptions(ClearCacheMethods.ClearAllBundleFiles)).AsUniTask(ct);
                await package.ClearCacheAsync(new ClearCacheOptions(ClearCacheMethods.ClearAllManifestFiles)).AsUniTask(ct);
                Log.Info("已清理 YooAsset 下载缓存（内置包保持不变）", LogTag.Content);
                return true;
            }
            catch (OperationCanceledException) when (ct.IsCancellationRequested)
            {
                throw;
            }
            catch (Exception ex)
            {
                Log.Warning($"清理 YooAsset 下载缓存失败：{ex.Message}", LogTag.Content);
                return false;
            }
        }

        public async UniTask<AssetLease<T>> AcquireAsync<T>(string location, ContentGeneration generation = default, CancellationToken ct = default)
            where T : class
        {
            ThrowIfDisposed();
            if (string.IsNullOrEmpty(location)) throw new ArgumentNullException(nameof(location));
            if (Volatile.Read(ref _initialized) == 0)
                throw new InvalidOperationException($"YooAssetContentService 未初始化——先 InitializeAsync（{location}）");

            ContentGeneration gen = generation.ReleaseId == null ? _generation : generation;
            SharedLoadCoordinator<LoadKey, AssetHandle> loads = _loads;
            AssetLease<AssetHandle> handleLease = await loads.AcquireAsync(new LoadKey(gen, location, typeof(T)), ct);
            if (_disposed || !ReferenceEquals(loads, _loads) || !IsInitialized)
            {
                handleLease.Dispose();
                throw new ObjectDisposedException(nameof(YooAssetContentService));
            }

            AssetHandle handle = handleLease.Asset;
            if (handle.AssetObject is T typed)
                return new AssetLease<T>(location, typed, _ => handleLease.Dispose());

            handleLease.Dispose();
            throw new InvalidOperationException(
                $"资源类型不符:{location} 期望 {typeof(T).Name} 实得 {handle.AssetObject?.GetType().Name ?? "null"}");
        }

        public IReadOnlyList<string> ListAssetPathsByTag(string tag)
        {
            ThrowIfDisposed();
            if (string.IsNullOrEmpty(tag)) return Array.Empty<string>();
            AssetInfo[] infos = RequirePackage().GetAssetInfos(tag);
            if (infos == null || infos.Length == 0) return Array.Empty<string>();
            var paths = new string[infos.Length];
            for (int i = 0; i < infos.Length; i++) paths[i] = infos[i].AssetPath;
            return paths;
        }

        public bool IsLocationValid(string location)
            => !string.IsNullOrEmpty(location) && RequirePackage().IsLocationValid(location);

        internal SceneHandle LoadSceneAsync(string location, LoadSceneMode mode)
            => RequirePackage().LoadSceneAsync(location, mode);

        public async UniTask ShutdownAsync(CancellationToken ct = default)
        {
            ThrowIfDisposed();
            ct.ThrowIfCancellationRequested();
            if (Interlocked.Exchange(ref _transitioning, 1) != 0)
                throw new InvalidOperationException("内容运行时正在切换");
            try
            {
                Interlocked.Exchange(ref _initialized, 0);
                List<Exception> failures = null;
                try { _loads.Dispose(); }
                catch (Exception error) { (failures ??= new List<Exception>()).Add(error); }
                try { await DestroyOwnedPackageAsync(); }
                catch (Exception error) { (failures ??= new List<Exception>()).Add(error); }
                if (!_disposed) _loads = new SharedLoadCoordinator<LoadKey, AssetHandle>(LoadHandleAsync, UnloadHandle);
                if (failures != null) throw new AggregateException("内容停机清理失败", failures).Flatten();
            }
            finally
            {
                Interlocked.Exchange(ref _transitioning, 0);
            }
        }

        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true;
            Interlocked.Exchange(ref _initialized, 0);
            try { _loads.Dispose(); }
            finally { DestroyOwnedPackageAsync().ForgetLogged("YooAssetContentService.Dispose"); }
        }

        private async UniTask DestroyOwnedPackageAsync()
        {
            ResourcePackage package = _package;
            bool owned = _ownsPackage;
            _package = null;
            _ownsPackage = false;
            if (package == null || !owned || _applicationExitToken.IsCancellationRequested) return;
            if (!IsRegisteredPackage(package)) return;

            try
            {
                if (package.InitializeStatus == EOperationStatus.Processing)
                    await UniTask.WaitUntil(() => !IsRegisteredPackage(package)
                        || package.InitializeStatus != EOperationStatus.Processing);
                if (IsRegisteredPackage(package))
                {
                    await package.DestroyPackageAsync().AsUniTask(CancellationToken.None);
                    if (IsRegisteredPackage(package)) YooAssets.RemovePackage(DefaultPackageName);
                }
            }
            catch (Exception) when (!IsRegisteredPackage(package))
            {
                // 全局 Destroy 已接管，无需重试。
            }
        }

        private static bool IsRegisteredPackage(ResourcePackage package)
            => YooAssets.IsInitialized
               && YooAssets.TryGetPackage(DefaultPackageName, out ResourcePackage current)
               && ReferenceEquals(current, package);

        private ResourcePackage RequirePackage()
        {
            ThrowIfDisposed();
            ResourcePackage package = _package;
            if (Volatile.Read(ref _initialized) == 0 || package == null)
                throw new InvalidOperationException("内容服务未初始化——先 InitializeAsync");
            return package;
        }

        private void ThrowIfDisposed()
        {
            if (_disposed) throw new ObjectDisposedException(nameof(YooAssetContentService));
        }

        private async UniTask<AssetHandle> LoadHandleAsync(LoadKey key, CancellationToken ct)
        {
            AssetHandle handle = key.Type != null
                ? RequirePackage().LoadAssetAsync(key.Location, key.Type)
                : RequirePackage().LoadAssetAsync(key.Location);
            try
            {
                await handle.AsUniTask(ct);
                return handle;
            }
            catch (OperationCanceledException)
            {
                if (handle.IsValid) handle.Release();
                throw;
            }
            catch (Exception ex)
            {
                if (handle.IsValid) handle.Release();
                throw new InvalidOperationException($"资源加载失败:{key.Location}", ex);
            }
        }

        private static void UnloadHandle(LoadKey key, AssetHandle handle)
        {
            if (handle.IsValid) handle.Release();
        }
    }
}
