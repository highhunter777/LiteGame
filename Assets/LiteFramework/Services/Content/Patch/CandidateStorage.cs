using System.Collections.Generic;
using System.Threading;
using System;
using Cysharp.Threading.Tasks;
using LiteFramework.Core.IO;
using LiteFramework.Services.Content.Loading;
using LiteFramework.Services.Content.Release;
using LiteFramework;

namespace LiteFramework.Services.Content.Patch
{
    /// <summary>
    /// 候选资产包根判定（《热更与内容发布专项设计》§7/§8）：资源包初始化时决定"是否以**已确认候选**的 资产包根启动"。
    /// </summary>
    public static class CandidateBundleRootResolver
    {
        /// <summary>YooAsset 内置包版本文件名（包名 + ".version"——与 BuiltinFileSystem 版本应答同约定）。</summary>
        public static string VersionFileName(string packageName)
            => (string.IsNullOrEmpty(packageName) ? "DefaultPackage" : packageName) + ".version";

        /// <summary>
        /// 是否以已确认候选的资产包根初始化（false = 沿用内置包根）。
        /// </summary>
        /// <param name="confirmedReleaseId">激活记录的已确认发布身份（null/空/内置 = 无候选）。</param>
        /// <param name="candidateBundleRootRelative">候选资产包根相对路径（= <see cref="ReleaseLayout.CandidateBundleRootRelative"/>）。</param>
        /// <param name="packageName">YooAsset 包名（版本文件名由此派生）。</param>
        /// <param name="fileExists">相对路径存在性探测（注入以便零 IO 单测）。</param>
        public static bool IsCandidateBundleReady(string confirmedReleaseId, string candidateBundleRootRelative,
            string packageName, Func<string, bool> fileExists)
        {
            if (fileExists == null) throw new ArgumentNullException(nameof(fileExists));
            if (string.IsNullOrEmpty(confirmedReleaseId)) return false;
            if (string.Equals(confirmedReleaseId, ContentGeneration.Default.ReleaseId, StringComparison.Ordinal))
                return false;
            if (string.IsNullOrEmpty(candidateBundleRootRelative)) return false;

            return fileExists(candidateBundleRootRelative + "/" + VersionFileName(packageName));
        }
    }

    /// <summary>按发布隔离获取与校验；已确认目录只读，失败只回收未确认发布。</summary>
    public sealed class ReleaseCandidateStorage : ICandidateFetcher, ICandidateFileSource
    {
        private readonly string _root;
        private readonly IFileStore _files;
        private readonly ActivationTransactionStore _activations;
        private readonly Func<string, ICandidateFetcher> _fetcherFactory;
        private string _selectedRoot;

        public ReleaseCandidateStorage(string candidateRoot, IFileStore files,
            ActivationTransactionStore activations, Func<string, ICandidateFetcher> fetcherFactory)
        {
            _root = ReleaseLayout.RequireCandidateRoot(candidateRoot, nameof(candidateRoot));
            _files = files ?? throw new ArgumentNullException(nameof(files));
            _activations = activations ?? throw new ArgumentNullException(nameof(activations));
            _fetcherFactory = fetcherFactory ?? throw new ArgumentNullException(nameof(fetcherFactory));
        }

        public string RootFor(ReleaseManifest manifest)
        {
            if (manifest == null) throw new ArgumentNullException(nameof(manifest));
            return IsConfirmed(manifest.ReleaseId)
                ? ReleaseLayout.ConfirmedRoot(_files, _activations.Current.ConfirmedReleaseId, _root)
                : ReleaseLayout.ReleaseRoot(_root, manifest.ReleaseId);
        }

        public async UniTask<CandidateFetchResult> FetchAsync(ReleaseManifest manifest,
            DownloadPlan plan, CancellationToken ct = default)
        {
            ct.ThrowIfCancellationRequested();
            string legacyIdentity = _root + "/" + ReleaseLayout.LegacyConfirmedReleaseFile;
            if (!_files.Exists(legacyIdentity))
                _files.WriteAllText(legacyIdentity, _activations.Current.ConfirmedReleaseId);
            _selectedRoot = RootFor(manifest);
            if (IsConfirmed(manifest.ReleaseId))
            {
                // 同一发布重跑只复核现有字节，不允许再次下载覆盖唯一恢复版本。
                var paths = new List<string>();
                foreach (string path in FileSystemCandidateFileSource.ListAll(_files, _selectedRoot))
                    if (!path.StartsWith(ReleaseLayout.ReleasesDirectory + "/", StringComparison.Ordinal)
                        && !path.StartsWith(".tmp/", StringComparison.Ordinal)
                        && path != ReleaseLayout.LegacyConfirmedReleaseFile) paths.Add(path);
                return CandidateFetchResult.Ok(paths);
            }
            return await _fetcherFactory(_selectedRoot).FetchAsync(manifest, plan, ct);
        }

        public ICandidateFile Open(string path)
        {
            if (_selectedRoot == null) throw new InvalidOperationException("候选获取尚未选择发布目录");
            return new FileSystemCandidateFileSource(_selectedRoot, _files).Open(path);
        }

        public UniTask CleanupTempAsync(string releaseId, CancellationToken ct = default)
        {
            if (string.IsNullOrEmpty(releaseId) || IsConfirmed(releaseId)) return UniTask.CompletedTask;
            try
            {
                _files.DeleteDirectory(ReleaseLayout.ReleaseRoot(_root, releaseId));
            }
            catch (Exception)
            {
                // 清理不抛；未确认目录残留不能改变已确认选择。
            }
            return UniTask.CompletedTask;
        }

        private bool IsConfirmed(string releaseId)
            => string.Equals(releaseId, _activations.Current.ConfirmedReleaseId, StringComparison.Ordinal);
    }

    /// <summary>每次为候选的固定目录构造探针；与候选校验共用同一根选择。</summary>
    public sealed class ReleaseCandidateHealthCheck : ICandidateHealthCheck
    {
        private readonly ReleaseCandidateStorage _storage;
        private readonly Func<string, ICandidateHealthCheck> _factory;

        public ReleaseCandidateHealthCheck(ReleaseCandidateStorage storage,
            Func<string, ICandidateHealthCheck> factory)
        {
            _storage = storage ?? throw new ArgumentNullException(nameof(storage));
            _factory = factory ?? throw new ArgumentNullException(nameof(factory));
        }

        public UniTask<string> CheckAsync(ReleaseManifest candidate, CancellationToken ct = default)
            => _factory(_storage.RootFor(candidate)).CheckAsync(candidate, ct);
    }
}
