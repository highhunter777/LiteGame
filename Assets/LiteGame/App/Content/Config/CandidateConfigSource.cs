using System.Collections.Generic;
using LiteSim.Config;
using System;
using LiteFramework;
using LiteFramework.Core.IO;
using LiteFramework.Services.Content.Release;
using LiteFramework.Services.Content.Loading;
using System.Threading;
using Cysharp.Threading.Tasks;
using Luban;
using cfg;
using LiteFramework.Services.Content.Patch;

namespace LiteGame.App.Content.Config
{
    /// <summary>
    /// 候选 config/ 段只读来源（《热更与内容发布专项设计》§8/§10）。
    /// </summary>
    public interface ICandidateConfigSource
    {
        /// <summary>已确认候选（ReleaseId != builtin）且候选根下存在 config/ 目录。未确认时恒 false。</summary>
        bool HasConfigSegment { get; }

        /// <summary>
        /// 读取全量表字节。key = TableLayout.TableName(file)（Luban loader 的裸表名），
        /// value = 原始 .bytes。任何一张缺失/为空 → false 并给出可诊断 reason。
        /// </summary>
        bool TryReadAll(out IReadOnlyDictionary<string, byte[]> tables, out string problem);
    }

    /// <summary>
    /// ICandidateConfigSource 的文件系统实现：候选根 config/ 段 → 全量表字节。
    /// </summary>
    public sealed class CandidateConfigSource : ICandidateConfigSource
    {
        private readonly IFileStore _files;
        private readonly Func<ContentGeneration> _generation;

        public CandidateConfigSource(IFileStore files, Func<ContentGeneration> generation)
        {
            _files = files ?? throw new ArgumentNullException(nameof(files));
            _generation = generation ?? throw new ArgumentNullException(nameof(generation));
        }

        public bool HasConfigSegment
        {
            get
            {
                ContentGeneration generation = _generation();
                if (string.IsNullOrEmpty(generation.ReleaseId)
                    || string.Equals(generation.ReleaseId, ContentGeneration.BuiltinReleaseId, StringComparison.Ordinal))
                    return false;
                return HasConfigDirectory(_files, ReleaseLayout.ConfirmedRoot(_files, generation.ReleaseId));
            }
        }

        public bool TryReadAll(out IReadOnlyDictionary<string, byte[]> tables, out string problem)
        {
            ContentGeneration generation = _generation();
            if (string.Equals(generation.ReleaseId, ContentGeneration.BuiltinReleaseId, StringComparison.Ordinal)
                || string.IsNullOrEmpty(generation.ReleaseId))
            {
                tables = null;
                problem = "无已确认候选的 config/ 段";
                return false;
            }
            return TryReadAllAt(_files, ReleaseLayout.ConfirmedRoot(_files, generation.ReleaseId), out tables, out problem);
        }

        /// <summary>候选根 config/ 是否存在（健康探针在确认前使用——不依赖激活代次）。</summary>
        public static bool HasConfigDirectory(IFileStore files, string candidateRoot)
            => files != null && !string.IsNullOrEmpty(candidateRoot)
               && files.DirectoryExists(candidateRoot.TrimEnd('/') + "/" + ReleaseLayout.ConfigPrefix.TrimEnd('/'));

        /// <summary>从指定候选根读全量表字节（健康探针用；不做代次判断）。</summary>
        public static bool TryReadAllAt(IFileStore files, string candidateRoot,
            out IReadOnlyDictionary<string, byte[]> tables, out string problem)
        {
            if (files == null) throw new ArgumentNullException(nameof(files));
            string root = ReleaseLayout.RequireCandidateRoot(candidateRoot, nameof(candidateRoot));

            var cache = new Dictionary<string, byte[]>(TableLayout.Files.Length, StringComparer.Ordinal);
            foreach (string file in TableLayout.Files)
            {
                string rel = root + "/" + ReleaseLayout.ConfigPrefix + file + ".bytes";
                byte[] bytes = files.ReadAllBytes(rel);
                if (bytes == null || bytes.Length == 0)
                {
                    tables = null;
                    problem = "候选 config 缺表或空表：" + rel;
                    return false;
                }
                cache[TableLayout.TableName(file)] = bytes;
            }

            tables = cache;
            problem = null;
            return true;
        }
    }

    /// <summary>
    /// 候选 config/ 段的激活前语义校验（H4-2）： 全量表字节 → 候选 cfg.Tables → ConfigTableValidator.Validate。
    /// </summary>
    public sealed class ConfigCandidateHealthProbe : IHealthProbe
    {
        private readonly IFileStore _files;
        private readonly string _candidateRoot;

        public ConfigCandidateHealthProbe(IFileStore files,
            string candidateRoot = ReleaseLayout.CandidateRootRelative)
        {
            _files = files ?? throw new ArgumentNullException(nameof(files));
            _candidateRoot = ReleaseLayout.RequireCandidateRoot(candidateRoot, nameof(candidateRoot));
        }

        public string Name => "candidate-config-tables";

        public UniTask<string> CheckAsync(ReleaseManifest candidate, CancellationToken ct = default)
        {
            if (candidate == null) return UniTask.FromResult("候选为空");
            if (!CandidateConfigSource.HasConfigDirectory(_files, _candidateRoot))
                return UniTask.FromResult<string>(null);
            if (ct.IsCancellationRequested) return UniTask.FromResult("候选配置校验已取消");

            if (!CandidateConfigSource.TryReadAllAt(_files, _candidateRoot,
                    out IReadOnlyDictionary<string, byte[]> bytes, out string problem))
                return UniTask.FromResult(problem);

            try
            {
                var tables = new Tables(file =>
                {
                    if (!bytes.TryGetValue(file, out byte[] tableBytes) || tableBytes == null)
                        throw new InvalidOperationException($"候选配置缺表：{file}");
                    return new ByteBuf(tableBytes);
                });
                return UniTask.FromResult(ConfigTableValidator.Validate(tables));
            }
            catch (Exception ex)
            {
                return UniTask.FromResult("候选配置建表失败：" + ex.Message);
            }
        }
    }
}
