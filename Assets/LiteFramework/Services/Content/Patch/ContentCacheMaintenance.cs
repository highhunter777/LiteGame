using System.Threading;
using System;
using Cysharp.Threading.Tasks;
using LiteFramework.Core.IO;
using LiteFramework.Core.Logging;
using LiteFramework.Services.Content.Loading;
using LiteFramework.Services.Content.Release;
using LiteFramework;

namespace LiteFramework.Services.Content.Patch
{
    /// <summary>
    /// 受控内容缓存清理端口（恢复动作「清缓存」的实现面，《客户端依赖注入专项设计》§6.2）： 清的是**下载产物**（候选根 `config/code/bundle`），不是内置包根；清理后激活记录回退 builtin。
    /// </summary>
    public interface IContentCacheMaintenance
    {
        /// <summary>清空受控内容缓存并把激活记录回退 builtin（幂等）。</summary>
        UniTask<ContentCacheClearResult> ClearAsync(CancellationToken ct = default);
    }

    /// <summary>受控内容缓存清理结果（恢复链诊断面——如实记录删了什么、记录是否回退）。</summary>
    public readonly struct ContentCacheClearResult
    {
        public ContentCacheClearResult(bool cleared, int deletedFiles, long deletedBytes, bool rolledBackToBuiltin)
        {
            Cleared = cleared;
            DeletedFiles = deletedFiles;
            DeletedBytes = deletedBytes;
            RolledBackToBuiltin = rolledBackToBuiltin;
        }

        /// <summary>本次是否真的删了产物（false = 目录本就为空/不存在，幂等调用）。</summary>
        public bool Cleared { get; }

        /// <summary>删除的文件数（删除前清点）。</summary>
        public int DeletedFiles { get; }

        /// <summary>删除的字节数（删除前清点）。</summary>
        public long DeletedBytes { get; }

        /// <summary>激活记录是否已回退 builtin（下一次启动确定使用内置内容）。</summary>
        public bool RolledBackToBuiltin { get; }

        public override string ToString()
            => $"cleared={Cleared} files={DeletedFiles} bytes={DeletedBytes} rollback={RolledBackToBuiltin}";
    }

    /// <summary>
    /// 受控内容缓存清理（《热更与内容发布专项设计》§8 失败隔离；恢复动作面）。
    /// </summary>
    public sealed class ContentCacheMaintenance : IContentCacheMaintenance
    {
        /// <summary>恢复动作原因（写入 <see cref="ActivationRecord.LastFailure"/>，可诊断）。</summary>
        public const string RollbackReason = "恢复动作：清理受控内容缓存";

        private readonly IContentService _content;
        private readonly IFileStore _files;
        private readonly ActivationTransactionStore _activations;

        public ContentCacheMaintenance(IContentService content, IFileStore files,
            ActivationTransactionStore activations)
        {
            _content = content ?? throw new ArgumentNullException(nameof(content));
            _files = files ?? throw new ArgumentNullException(nameof(files));
            _activations = activations ?? throw new ArgumentNullException(nameof(activations));
        }

        public async UniTask<ContentCacheClearResult> ClearAsync(CancellationToken ct = default)
        {
            ct.ThrowIfCancellationRequested();

            // 恢复动作在内容安全窗口执行；先释放运行时，再回收有明确在途身份的目录。
            await _content.ShutdownAsync(ct);
            string pending = _activations.Current.PendingReleaseId;
            string confirmed = _activations.Current.ConfirmedReleaseId;
            string root = string.IsNullOrEmpty(pending)
                || string.Equals(pending, confirmed, StringComparison.Ordinal)
                ? null : ReleaseLayout.ReleaseRoot(ReleaseLayout.CandidateRootRelative, pending);
            string[] files = root == null ? Array.Empty<string>() : _files.GetFilesRecursive(root);
            long bytes = 0;
            for (int i = 0; i < files.Length; i++)
            {
                long length = _files.GetFileLength(files[i]);
                if (length > 0) bytes += length;
            }
            if (root != null) _files.DeleteDirectory(root);
            _activations.AbandonCandidate(RollbackReason);

            var result = new ContentCacheClearResult(files.Length > 0, files.Length, bytes, false);
            Log.Info($"受控内容缓存已清理（{result}），保留已确认内容 {confirmed}", LogTag.Content);
            return result;
        }
    }
}
