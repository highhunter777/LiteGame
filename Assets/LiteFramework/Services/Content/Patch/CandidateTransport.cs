using System.Collections.Generic;
using System.Threading;
using System;
using Cysharp.Threading.Tasks;
using LiteFramework.Core.IO;
using LiteFramework.Core.Serialization;
using LiteFramework.Services.Content.Release;

namespace LiteFramework.Services.Content.Patch
{
    /// <summary>
    /// 候选文件读句柄（下载、候选校验与容量）。
    /// </summary>
    public interface ICandidateFile
    {
        /// <summary>相对候选根的正斜杠路径（与 <see cref="ReleaseFileEntry.Path"/> 同形）。</summary>
        string Path { get; }

        /// <summary>实际字节长度。</summary>
        long Length { get; }

        /// <summary>读取完整字节；失败返回 null（视为缺失/不可读——调用方按校验失败处理，不抛）。</summary>
        byte[] ReadAll();
    }

    /// <summary>
    /// 候选文件访问端口（IO 由装配点提供：Player 用文件系统，测试用内存假件）。
    /// **Core 不依赖 System.IO 具体实现**——与 <see cref="IActivationRecordIO"/> 同一纪律。
    /// </summary>
    public interface ICandidateFileSource
    {
        /// <summary>打开一个候选文件；不存在/不可读返回 null（调用方按缺失处理）。</summary>
        ICandidateFile Open(string path);
    }

    /// <summary>
    /// 一份候选提案：先验证描述的结构/预算与签名，再依据可信描述计划下载。
    /// </summary>
    public readonly struct CandidateOffer
    {
        public readonly ReleaseManifest Manifest;
        public readonly byte[] SignedBytes;
        public readonly byte[] Signature;

        public CandidateOffer(ReleaseManifest manifest, byte[] signedBytes, byte[] signature)
        {
            Manifest = manifest;
            SignedBytes = signedBytes;
            Signature = signature;
        }

        /// <summary>无候选（已是最新 / 无发布通道）。</summary>
        public bool IsEmpty => Manifest == null;
    }

    /// <summary>
    /// 候选内容获取结果。
    /// </summary>
    public readonly struct CandidateFetchResult
    {
        public readonly bool Succeeded;
        public readonly DownloadFailureInfo Failure;

        /// <summary>落盘文件路径集合（相对候选根，正斜杠）。成功时非空。</summary>
        public readonly IReadOnlyList<string> Paths;

        public CandidateFetchResult(bool succeeded, DownloadFailureInfo failure, IReadOnlyList<string> paths)
        {
            Succeeded = succeeded;
            Failure = failure;
            Paths = paths;
        }

        public static CandidateFetchResult Ok(IReadOnlyList<string> paths)
            => new CandidateFetchResult(true, default, paths);

        public static CandidateFetchResult Fail(DownloadFailureKind kind, string path = null, string detail = null)
            => new CandidateFetchResult(false, new DownloadFailureInfo(kind, path, detail: detail), null);
    }

    /// <summary>
    /// 候选来源端口。
    /// </summary>
    public interface ICandidateProvider
    {
        /// <summary>取候选；无候选返回 <see cref="CandidateOffer.IsEmpty"/> 为 true 的结果（不是异常）。</summary>
        UniTask<CandidateOffer> TryGetCandidateAsync(CancellationToken ct = default);
    }

    /// <summary>
    /// 候选内容获取端口：只下载固定 Release 的不可变文件。
    /// </summary>
    public interface ICandidateFetcher
    {
        UniTask<CandidateFetchResult> FetchAsync(
            ReleaseManifest manifest, DownloadPlan plan, CancellationToken ct = default);

        /// <summary>
        /// 清理属于指定发布的临时文件。
        /// </summary>
        UniTask CleanupTempAsync(string releaseId, CancellationToken ct = default);
    }

    /// <summary>
    /// 候选文件访问的 FileSystem 适配（《热更与内容发布专项设计》§7）。
    /// </summary>
    public sealed class FileSystemCandidateFileSource : ICandidateFileSource
    {
        private readonly string _rootDir;
        private readonly IFileStore _files;

        /// <param name="rootDir">候选根（IFileStore 相对路径）。</param>
        public FileSystemCandidateFileSource(string rootDir, IFileStore files = null)
        {
            _rootDir = ReleaseLayout.RequireCandidateRoot(rootDir, nameof(rootDir));
            _files = files ?? throw new System.ArgumentNullException(nameof(files), "IFileStore 未注入");
        }

        public ICandidateFile Open(string path)
        {
            if (string.IsNullOrEmpty(path)) return null;

            string full = _rootDir + "/" + path;
            long len = _files.GetFileLength(full);
            if (len < 0) return null;                     // 不存在 = null（调用方按缺失处理）
            return new FileSystemCandidateFile(_files, full, path, len);
        }

        /// <summary>候选根下全部文件的**相对路径**（双向差异的"多"一侧；注入端口版本）。</summary>
        public static IReadOnlyList<string> ListAll(IFileStore files, string rootDir)
        {
            if (files == null) throw new ArgumentNullException(nameof(files));
            string prefix = rootDir.TrimEnd('/') + "/";
            string[] full = files.GetFilesRecursive(rootDir);
            var result = new List<string>(full.Length);
            foreach (string f in full)
                result.Add(f.StartsWith(prefix, StringComparison.Ordinal) ? f.Substring(prefix.Length) : f);
            return result;
        }

        private sealed class FileSystemCandidateFile : ICandidateFile
        {
            /// <summary>清单路径（相对候选根）——校验诊断用。</summary>
            public string Path { get; }

            private readonly string _fullPath;
            private readonly IFileStore _files;

            public long Length { get; }

            public FileSystemCandidateFile(IFileStore files, string fullPath, string declaredPath, long length)
            {
                _files = files;
                _fullPath = fullPath;
                Path = declaredPath;
                Length = length;
            }

            public byte[] ReadAll() => _files.ReadAllBytes(_fullPath);
        }
    }

    /// <summary>
    /// 从 FileSystem 读候选信封（§6）。只读**一个**约定路径：存在即返回提案，不存在即无候选。
    /// 真实发布通道（CDN/发布服务）属 H3-b，本实现**不发起任何网络请求**。
    /// </summary>
    public sealed class FileSystemCandidateProvider : ICandidateProvider
    {
        /// <summary>约定候选信封路径（FileSystem 相对路径）。</summary>
        public const string DefaultOfferPath = "content/candidate.json";

        private readonly string _offerPath;
        private readonly IFileStore _files;

        private readonly IJsonCodec _json;

        public FileSystemCandidateProvider(IJsonCodec json,
            string offerPath = DefaultOfferPath, IFileStore files = null)
        {
            _json = json ?? throw new ArgumentNullException(nameof(json));
            _offerPath = string.IsNullOrEmpty(offerPath) ? DefaultOfferPath : offerPath;
            _files = files ?? throw new System.ArgumentNullException(nameof(files), "IFileStore 未注入");
        }

        public UniTask<CandidateOffer> TryGetCandidateAsync(CancellationToken ct = default)
        {
            if (ct.IsCancellationRequested) return UniTask.FromResult(default(CandidateOffer));
            if (!_files.Exists(_offerPath)) return UniTask.FromResult(default(CandidateOffer));

            string json = _files.ReadAllText(_offerPath);
            return UniTask.FromResult(SignedManifestEnvelope.Parse(json, _json));
        }
    }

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
