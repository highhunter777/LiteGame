using System;
using System.Collections.Generic;
using System.Threading;
using Cysharp.Threading.Tasks;
using LiteFramework.Core.IO;
using LiteFramework.Services.Content.Activation;
using LiteFramework.Services.Content.Release;


namespace LiteFramework.Services.Content.Candidate
{
    /// <summary>
    /// 本地目录候选获取（§7 的最小实现）。
    /// </summary>
    public sealed class LocalDirectoryCandidateFetcher : ICandidateFetcher
    {
        private readonly string _candidateRoot;
        private readonly IFileStore _files;
        private readonly string _sourceRoot;

        /// <param name="candidateRoot">候选根（IFileStore 相对路径）。</param>
        public LocalDirectoryCandidateFetcher(string candidateRoot, IFileStore files = null, string sourceRoot = null)
        {
            _candidateRoot = ReleaseLayout.RequireCandidateRoot(candidateRoot, nameof(candidateRoot));
            _sourceRoot = sourceRoot == null ? _candidateRoot : ReleaseLayout.RequireCandidateRoot(sourceRoot, nameof(sourceRoot));
            _files = files ?? throw new System.ArgumentNullException(nameof(files), "IFileStore 未注入");
        }

        public UniTask<CandidateFetchResult> FetchAsync(
            ReleaseManifest manifest, DownloadPlan plan, CancellationToken ct = default)
        {
            if (ct.IsCancellationRequested)
                return UniTask.FromResult(CandidateFetchResult.Fail(DownloadFailureKind.Canceled));

            if (!_files.DirectoryExists(_sourceRoot))
                return UniTask.FromResult(CandidateFetchResult.Fail(
                    DownloadFailureKind.SourceUnavailable, detail: $"候选根不存在：{_candidateRoot}"));

            // 逐清单项核对落盘存在性；**清单外文件一并返回**，交由 CandidateContentVerifier 做双向差异——本实现不替校验器下结论。
            var paths = new List<string>();
            foreach (ReleaseFileEntry f in manifest.Files)
            {
                if (ct.IsCancellationRequested)
                    return UniTask.FromResult(CandidateFetchResult.Fail(DownloadFailureKind.Canceled));

                if (_files.GetFileLength(_sourceRoot + "/" + f.Path) < 0)
                    return UniTask.FromResult(CandidateFetchResult.Fail(
                        DownloadFailureKind.FileMissing, f.Path,
                        detail: $"候选根下不存在：{_candidateRoot}/{f.Path}"));
                if (!string.Equals(_sourceRoot, _candidateRoot, StringComparison.Ordinal))
                    _files.WriteAllBytes(_candidateRoot + "/" + f.Path, _files.ReadAllBytes(_sourceRoot + "/" + f.Path));
                paths.Add(f.Path);
            }

            // 追加清单外文件（路径同样相对候选根）——校验器按清单比对时会判 UnexpectedFile。
            var declared = new HashSet<string>(StringComparer.Ordinal);
            foreach (ReleaseFileEntry f in manifest.Files) declared.Add(f.Path);

            foreach (string extra in FileSystemCandidateFileSource.ListAll(_files, _candidateRoot))
                if (!extra.StartsWith(ReleaseLayout.ReleasesDirectory + "/", StringComparison.Ordinal)
                    && !extra.StartsWith(".tmp/", StringComparison.Ordinal)
                    && extra != ReleaseLayout.LegacyConfirmedReleaseFile
                    && !declared.Contains(extra)) paths.Add(extra);

            return UniTask.FromResult(CandidateFetchResult.Ok(paths));
        }

        /// <summary>清单文件由源目录复制至隔离候选根；该根由 ReleaseCandidateStorage 负责清理，本端口不另建临时文件。</summary>
        public UniTask CleanupTempAsync(string releaseId, CancellationToken ct = default)
            => UniTask.CompletedTask;
    }
}
