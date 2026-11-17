using System.Collections.Generic;
using System;
using System.Threading;
using Cysharp.Threading.Tasks;
using LiteFramework;
using UnityEngine.SceneManagement;
using YooAsset;using LiteFramework.Core.IO;
using LiteFramework.Core.Logging;
using LiteFramework.Adapters.Unity.Async;
using LiteFramework.Services.Content.Activation;
using LiteFramework.Services.Content.Candidate;
using LiteFramework.Services.Content.Loading;
using LiteFramework.Services.Content.Release;
using LiteFramework.Services.Content.Version;using LiteFramework.Adapters.YooAsset;



namespace LiteFramework.Adapters.YooAsset
{
    /// <summary>
    /// IContentService 的 YooAsset 适配（《商业级通用客户端框架总设计》§8.1"用可注入 IContentService 取代静态所有权，YooAsset 作为后端" + §8.2 资源租约）。
    /// </summary>
    public sealed class YooAssetContentService : IContentService, IGenerationSink, IContentLocationCatalog, IContentCandidateRuntime
    {
        /// <summary>默认资源包名（包创建/冒烟/候选根判定共用）。</summary>
        public const string DefaultPackageName = "DefaultPackage";

        /// <summary>加载键：(内容代次, location, 类型)——§8.2"加载与缓存键包含代次"。</summary>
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

        private SharedLoadCoordinator<LoadKey, AssetHandle> _loads;
        private readonly IFileStore _files;
        private readonly CancellationToken _applicationExitToken;
        private ResourcePackage _package;
        private bool _ownsPackage;
        private bool _disposed;
        private static ResourcePackage s_retiringPackage;
        private static System.Threading.Tasks.Task s_packageRetirement;
        private static bool s_retirementFailed;
        private int _transitioning;
        private ContentGeneration _generation = ContentGeneration.Default;
        private int _initialized;                                 // 0=未 1=已

        /// <summary>内容服务是否已就绪（初始化成功后为真；关闭后为假）。</summary>
        public bool IsInitialized => Volatile.Read(ref _initialized) == 1;

        /// <summary>当前内容代次（诊断/激活事务切换点；切换由 PatchCoordinator 驱动）。</summary>
        public ContentGeneration CurrentGeneration => _generation;

        /// <summary>存活加载条目数（在途等待 + 有效持有——诊断/泄漏断言用）。</summary>
        public int LiveEntries => _loads.LiveEntryCount;

        public YooAssetContentService(IFileStore files = null)
        {
            _files = files ?? throw new System.ArgumentNullException(nameof(files), "IFileStore 未注入");
            _applicationExitToken = UnityEngine.Application.isPlaying
                ? UnityEngine.Application.exitCancellationToken : default;
            _loads = new SharedLoadCoordinator<LoadKey, AssetHandle>(LoadHandleAsync, UnloadHandle);
        }

        public async UniTask InitializeAsync(CancellationToken ct = default)
        {
            ThrowIfDisposed();
            if (IsInitialized) return;
            await BeginInitializeAsync(null, null, ct);
        }

        public async UniTask InitializeCandidateAsync(ReleaseManifest candidate, string candidateRoot,
            CancellationToken ct = default)
        {
            ThrowIfDisposed();
            if (candidate == null) throw new ArgumentNullException(nameof(candidate));
            if (IsInitialized) throw new InvalidOperationException("候选初始化必须先停止当前内容运行时");
            await BeginInitializeAsync(candidate, ReleaseLayout.RequireCandidateRoot(candidateRoot, nameof(candidateRoot)), ct);
        }

        private async UniTask BeginInitializeAsync(ReleaseManifest candidate, string candidateRoot, CancellationToken ct)
        {
            if (Interlocked.Exchange(ref _transitioning, 1) != 0)
                throw new InvalidOperationException("内容运行时正在切换");
            try
            {
                ct.ThrowIfCancellationRequested();
                if (s_retiringPackage != null) await ObserveRetirementAsync();
                ThrowIfDisposed();
                ActivationRecord record = new FileActivationRecordIO(files: _files).TryLoad();
                string bundleRoot = candidate == null ? ResolveConfirmedBundleRoot(record)
                    : ResolveCandidateBundleRoot(candidate, candidateRoot);
                if (candidate != null && YooAssets.IsInitialized
                    && YooAssets.TryGetPackage(DefaultPackageName, out _))
                    throw new InvalidOperationException("候选不能替换外部拥有的资源包");
                await InitializePackageAsync(bundleRoot, ct);
                ct.ThrowIfCancellationRequested();
                ThrowIfDisposed();
                _generation = candidate == null ? GenerationOf(record)
                    : new ContentGeneration(candidate.ReleaseId, (record?.ConfirmedVersion ?? 0) + 1);
                Interlocked.Exchange(ref _initialized, 1);
            }
            catch (Exception failure)
            {
                Interlocked.Exchange(ref _initialized, 0);
                List<Exception> cleanup = null;
                try { _loads.Dispose(); }
                catch (Exception error) { (cleanup ??= new List<Exception>()).Add(error); }
                try { await RetireOwnedPackage(); }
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

        private string ResolveCandidateBundleRoot(ReleaseManifest candidate, string candidateRoot)
        {
            if (ReleaseLayout.BundleFiles(candidate).Count == 0) return null;
            string root = candidateRoot + "/" + ReleaseLayout.BundleRootRelative;
            if (!_files.Exists(root + "/" + CandidateBundleRootResolver.VersionFileName(DefaultPackageName)))
                throw new InvalidOperationException("候选资源包缺少版本文件");
            return string.Concat(UnityEngine.Application.persistentDataPath, "/", root);
        }

        /// <summary>资源包初始化（编辑器模拟 / Player 内置包）：版本与清单就绪后置包句柄。</summary>
        private async UniTask InitializePackageAsync(string builtinPackageRoot, CancellationToken ct)
        {
            if (!YooAssets.IsInitialized) YooAssets.Initialize();
            if (!YooAssets.TryGetPackage(DefaultPackageName, out ResourcePackage package))
            {
                package = YooAssets.CreatePackage(DefaultPackageName);
                _ownsPackage = true;
            }
            _package = package;

            // 另一实例正在初始化：等它结束后再决定认领（引导与用例可能同帧起跑）。
            if (package.InitializeStatus == EOperationStatus.Processing)
                await UniTask.WaitUntil(() => package.InitializeStatus != EOperationStatus.Processing, cancellationToken: ct);

            // 包已被其它实例初始化（引导与用例并存）：认领同一包，不重复初始化。
            if (package.PackageValid)
            {
                _package = package;
                UnityEngine.Debug.Log($"[Asset] ready package={DefaultPackageName} version={package.GetPackageVersion()} root={(string.IsNullOrEmpty(builtinPackageRoot) ? "builtin" : builtinPackageRoot)}");
                return;
            }

            InitializePackageOptions initializeOptions;
#if UNITY_EDITOR
            if (string.IsNullOrEmpty(builtinPackageRoot))
            {
                PackageBuildResult simulateResult =
                    EditorSimulateBuildInvoker.Build(DefaultPackageName, (int)EBundleType.VirtualAssetBundle);
                initializeOptions = new EditorSimulateModeOptions
                {
                    EditorFileSystemParameters =
                        FileSystemParameters.CreateDefaultEditorFileSystemParameters(simulateResult.PackageRootDirectory),
                };
            }
            else
#endif
            {
                initializeOptions = new OfflinePlayModeOptions
                {
                    BuiltinFileSystemParameters = string.IsNullOrEmpty(builtinPackageRoot)
                        ? FileSystemParameters.CreateDefaultBuiltinFileSystemParameters()
                        : FileSystemParameters.CreateDefaultBuiltinFileSystemParameters(builtinPackageRoot),
                };
            }
            await package.InitializePackageAsync(initializeOptions).AsUniTask(ct);
            ct.ThrowIfCancellationRequested();
            ThrowIfDisposed();
            RequestPackageVersionOperation versionOp = package.RequestPackageVersionAsync();
            await versionOp.AsUniTask(ct);
            ct.ThrowIfCancellationRequested();
            ThrowIfDisposed();
            LoadPackageManifestOperation manifestOp = package.LoadPackageManifestAsync(
                new LoadPackageManifestOptions(versionOp.PackageVersion, 60));
            await manifestOp.AsUniTask(ct);
            _package = package;

            // 冒烟标记（player-smoke.ps1 判据）：release Player 下 Log.Info 不落 Player.log，健康分支须用 Debug.Log 直打——非诊断残留，勿删（C1-⑩ 口径）。
            UnityEngine.Debug.Log($"[Asset] ready package={DefaultPackageName} version={package.GetPackageVersion()} root={(string.IsNullOrEmpty(builtinPackageRoot) ? "builtin" : builtinPackageRoot)}");
        }

        /// <summary>
        /// 解析已确认候选的资产包根绝对路径；不满足（无候选身份/版本文件缺失）返回 null = 沿用内置包根。
        /// 激活记录由调用方读一次后传入（与代次判定共用同一份记录，避免两次读盘得出不同结论）。
        /// </summary>
        private string ResolveConfirmedBundleRoot(ActivationRecord record)
        {
            if (record == null || string.IsNullOrEmpty(record.ConfirmedReleaseId)
                || record.ConfirmedReleaseId == ContentGeneration.BuiltinReleaseId) return null;
            string root = ReleaseLayout.ConfirmedRoot(_files, record.ConfirmedReleaseId)
                + "/" + ReleaseLayout.BundleRootRelative;
            if (!CandidateBundleRootResolver.IsCandidateBundleReady(record.ConfirmedReleaseId,
                root, DefaultPackageName, _files.Exists)) return null;
            return string.Concat(UnityEngine.Application.persistentDataPath, "/", root);
        }

        /// <summary>
        /// 启动代次固定到已确认内容；config-only 发布可使用内置资源包。
        /// </summary>
        private static ContentGeneration GenerationOf(ActivationRecord record)
        {
            if (record == null) return ContentGeneration.Default;
            string releaseId = string.IsNullOrEmpty(record.ConfirmedReleaseId)
                ? ContentGeneration.BuiltinReleaseId
                : record.ConfirmedReleaseId;
            return new ContentGeneration(releaseId, record.ConfirmedVersion);
        }

        /// <summary>
        /// 代次推进（<see cref="IGenerationSink"/>，《热更与内容发布专项设计》§9）。
        /// </summary>
        public void Advise(ContentGeneration generation)
        {
            ThrowIfDisposed();
            if (generation.ReleaseId == null) return;             // 未指定 = 不改动（防御：default 无身份）
            _generation = generation;
        }

        public async UniTask<AssetLease<T>> AcquireAsync<T>(string location, ContentGeneration generation = default, CancellationToken ct = default)
            where T : class
        {
            ThrowIfDisposed();
            if (string.IsNullOrEmpty(location)) throw new ArgumentNullException(nameof(location));
            if (Volatile.Read(ref _initialized) == 0)
                throw new InvalidOperationException($"YooAssetContentService 未初始化——先 InitializeAsync（{location}）");

            // generation 为 default（未指定）= 取当前代；显式携带 = 固定代（旧 Scope 不从 Current 混取新内容，§8.2）。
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
            {
                // 外层租约持有资产视图，释放转发到底层句柄租约（引用计数同一条链）。
                return new AssetLease<T>(location, typed, _ => handleLease.Dispose());
            }

            handleLease.Dispose();                                // 类型不符：立即归还底层引用再显性失败
            throw new InvalidOperationException(
                $"资源类型不符:{location} 期望 {typeof(T).Name} 实得 {handle.AssetObject?.GetType().Name ?? "null"}");
        }

        /// <summary>按 tag 列内容路径（YooAsset 侧：<c>GetAssetInfos</c>；3.0.5 该重载即按 tag 查询）。</summary>
        public IReadOnlyList<string> ListAssetPathsByTag(string tag)
        {
            ThrowIfDisposed();
            if (string.IsNullOrEmpty(tag)) return Array.Empty<string>();
            var infos = RequirePackage().GetAssetInfos(tag);
            if (infos == null || infos.Length == 0) return Array.Empty<string>();
            var paths = new string[infos.Length];
            for (int i = 0; i < infos.Length; i++) paths[i] = infos[i].AssetPath;
            return paths;
        }

        /// <summary>location 是否在当前代次清单内（<see cref="IContentLocationCatalog"/>；初始化后查询）。</summary>
        public bool IsLocationValid(string location)
            => !string.IsNullOrEmpty(location) && RequirePackage().IsLocationValid(location);

        /// <summary>场景句柄加载（SceneService 同程序集消费；未初始化抛）。</summary>
        internal SceneHandle LoadSceneAsync(string location, LoadSceneMode mode)
            => RequirePackage().LoadSceneAsync(location, mode);

        /// <summary>包句柄取件：未初始化即抛（内容问题显性失败，不静默给空）。</summary>
        private ResourcePackage RequirePackage()
        {
            ThrowIfDisposed();
            ResourcePackage package = _package;
            if (Volatile.Read(ref _initialized) == 0 || package == null)
                throw new InvalidOperationException("内容服务未初始化——先 InitializeAsync（ProcedurePreload 驱动）");
            return package;
        }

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
                try
                {
                    await RetireOwnedPackage();
                    _package = null;
                }
                catch (Exception error) { (failures ??= new List<Exception>()).Add(error); }
                if (!_disposed) _loads = new SharedLoadCoordinator<LoadKey, AssetHandle>(LoadHandleAsync, UnloadHandle);
                if (failures != null) throw new AggregateException("内容停机清理失败", failures).Flatten();
            }
            finally
            {
                Interlocked.Exchange(ref _transitioning, 0);
            }
        }

        /// <summary>永久关闭；重建只允许通过 ShutdownAsync 的可重启停机路径。</summary>
        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true;
            Interlocked.Exchange(ref _initialized, 0);
            try { _loads.Dispose(); }
            finally { RetireOwnedPackage().ForgetLogged("YooAssetContentService.Dispose"); }
        }

        private async UniTask RetireOwnedPackage()
        {
            ResourcePackage package = _package;
            if (package == null) return;
            // Unity 退出由 YooAssetsDriver 全局清理包；此时不得再向即将关闭的调度器排入操作。
            if (_applicationExitToken.IsCancellationRequested || !IsRegisteredPackage(package))
            {
                _ownsPackage = false;
                _package = null;
                return;
            }
            if (ReferenceEquals(s_retiringPackage, package))
                await ObserveRetirementAsync();
            else if (_ownsPackage)
            {
                _ownsPackage = false;
                s_retiringPackage = package;
                s_retirementFailed = false;
                s_packageRetirement = DestroyOwnedPackageAsync(package).AsTask();
                await s_packageRetirement;
            }
            if (ReferenceEquals(_package, package)) _package = null;
        }

        private static async UniTask ObserveRetirementAsync()
        {
            try { await s_packageRetirement; }
            catch (Exception error)
            {
                Log.Warning($"资源包清理失败，重试前保留所有权：{error.Message}", LogTag.Content);
                ResourcePackage package = s_retiringPackage;
                if (package == null) throw;
                if (s_retirementFailed)
                {
                    s_retirementFailed = false;
                    s_packageRetirement = DestroyOwnedPackageAsync(package).AsTask();
                }
                await s_packageRetirement;
            }
        }

        private static async UniTask DestroyOwnedPackageAsync(ResourcePackage package)
        {
            try
            {
                if (IsRegisteredPackage(package) && package.InitializeStatus == EOperationStatus.Processing)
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
                // 全局 Destroy 已接管此包的资源管理器和文件系统；不对失效会话重试销毁。
            }
            catch
            {
                s_retirementFailed = true;
                throw;
            }
            if (ReferenceEquals(s_retiringPackage, package))
            {
                s_retiringPackage = null;
                s_retirementFailed = false;
            }
        }

        private static bool IsRegisteredPackage(ResourcePackage package)
            => YooAssets.IsInitialized
                && YooAssets.TryGetPackage(DefaultPackageName, out ResourcePackage current)
                && ReferenceEquals(current, package);

        private void ThrowIfDisposed()
        {
            if (_disposed) throw new ObjectDisposedException(nameof(YooAssetContentService));
        }

        // ---- 底层加载/卸载（协调器回调，主线程）----。

        private async UniTask<AssetHandle> LoadHandleAsync(LoadKey key, CancellationToken ct)
        {
            AssetHandle handle = RequirePackage().LoadAssetAsync(key.Location);
            try
            {
                await handle.AsUniTask(ct);
                return handle;
            }
            catch (OperationCanceledException)
            {
                if (handle.IsValid) handle.Release();          // 取消路径：句柄立即归还（不留半截加载）
                throw;
            }
            catch (Exception ex)
            {
                if (handle.IsValid) handle.Release();
                throw new InvalidOperationException($"资源加载失败:{key.Location}", ex);   // 失败含 location（契约）
            }
        }

        private static void UnloadHandle(LoadKey key, AssetHandle handle)
        {
            if (handle.IsValid) handle.Release();              // YooAsset 引用计数递减——实际卸载由包调度
        }
    }
}
