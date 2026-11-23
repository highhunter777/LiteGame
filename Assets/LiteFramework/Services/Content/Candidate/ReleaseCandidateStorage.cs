using System;
using System.Collections.Generic;
using System.Threading;
using Cysharp.Threading.Tasks;
using LiteFramework.Core.IO;
using LiteFramework.Services.Content.Activation;
using LiteFramework.Services.Content.Health;
using LiteFramework.Services.Content.Release;

namespace LiteFramework.Services.Content.Candidate
{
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
