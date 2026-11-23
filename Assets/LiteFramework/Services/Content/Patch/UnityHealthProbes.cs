using System.Collections.Generic;
using System.Threading;
using System;
using Cysharp.Threading.Tasks;
using LiteFramework.Core.IO;
using LiteFramework.Services.Content.Loading;
using LiteFramework.Services.Content.Release;
using UnityEngine;

namespace LiteFramework.Services.Content.Patch
{
    /// <summary>
    /// 已发布资源的健康探针（§8"关键 UI/入口及其资源"）——**加载**而非仅存在性。
    /// </summary>
    public sealed class AssetsHealthProbe : IHealthProbe
    {
        private readonly IContentService _content;
        private readonly IReadOnlyList<string> _locations;

        public string Name => "entry-assets";

        /// <summary>最近一次检查中**属于当前代次**并实际加载校验的 location 数（证据行核对用）。</summary>
        public int LastChecked { get; private set; }

        /// <summary>最近一次检查中**不在当前代次清单内**而跳过的 location 数（证据行核对用）。</summary>
        public int LastSkipped { get; private set; }

        /// <param name="content">内容服务（与运行时同一条租约通道；实现 <see cref="IContentLocationCatalog"/> 时启用跳过判据）。</param>
        /// <param name="locations">关键入口资源的 location 列表（装配点注入）。</param>
        public AssetsHealthProbe(IContentService content, IReadOnlyList<string> locations)
        {
            _content = content ?? throw new ArgumentNullException(nameof(content));
            _locations = locations ?? Array.Empty<string>();
        }

        public async UniTask<string> CheckAsync(ReleaseManifest candidate, CancellationToken ct = default)
        {
            LastChecked = 0;
            LastSkipped = 0;
            if (_locations.Count == 0) return null;        // 未声明入口 = 本探针无覆盖项

            var catalog = _content as IContentLocationCatalog;
            var problems = new List<string>();
            foreach (string location in _locations)
            {
                if (ct.IsCancellationRequested) return "入口资源检查已取消";

                // 不属于当前代次 = 跳过（"内置代次没有候选专属入口"不是失败；属于但加载不出才是）。
                if (catalog != null && !catalog.IsLocationValid(location))
                {
                    LastSkipped++;
                    if (candidate != null && ReleaseLayout.BundleFiles(candidate).Count > 0)
                        problems.Add(location + "：候选资源清单缺少入口");
                    continue;
                }
                LastChecked++;
                try
                {
                    // 走真实加载路径；取到即释放（不计入长期持有）。
                    using (AssetLease<GameObject> lease = await _content.AcquireAsync<GameObject>(location, default, ct))
                    {
                        if (lease == null || lease.Asset == null) problems.Add(location + "：取到空资产");
                    }
                }
                catch (OperationCanceledException)
                {
                    return "入口资源检查已取消";
                }
                catch (Exception ex)
                {
                    problems.Add($"{location}：{ex.GetType().Name}");
                }
            }
            return problems.Count == 0 ? null : "入口资源不可加载：" + string.Join(", ", problems);
        }
    }

    /// <summary>候选程序集健康探针：形状与可读性；摘要与签名由发布清单/验签负责。</summary>
    public sealed class CodeAssembliesHealthProbe : IHealthProbe
    {
        private readonly string _candidateRoot;
        private readonly Func<ReleaseManifest, IReadOnlyList<CodeEntry>> _map;
        private readonly IFileStore _files;

        public string Name => "code-assemblies";

        public CodeAssembliesHealthProbe(string candidateRoot,
            Func<ReleaseManifest, IReadOnlyList<CodeEntry>> codeMap, IFileStore files)
        {
            _candidateRoot = ReleaseLayout.RequireCandidateRoot(candidateRoot, nameof(candidateRoot));
            _map = codeMap ?? throw new ArgumentNullException(nameof(codeMap));
            _files = files ?? throw new ArgumentNullException(nameof(files));
        }

        public UniTask<string> CheckAsync(ReleaseManifest candidate, CancellationToken ct = default)
        {
            if (candidate == null) return UniTask.FromResult("候选为空");
            IReadOnlyList<CodeEntry> entries = _map(candidate);
            if (entries == null || entries.Count == 0) return UniTask.FromResult<string>(null);
            foreach (CodeEntry entry in entries)
            {
                if (ct.IsCancellationRequested) return UniTask.FromResult("程序集健康检查已取消");
                byte[] bytes = _files.ReadAllBytes(_candidateRoot + "/" + entry.Path);
                if (bytes == null || bytes.Length < 2)
                    return UniTask.FromResult($"{entry.Name}：候选根下读不到或空文件（{entry.Path}）");
                if (bytes[0] != (byte)'M' || bytes[1] != (byte)'Z')
                    return UniTask.FromResult($"{entry.Name}：不是 PE 程序集（{entry.Path}）");
            }
            return UniTask.FromResult<string>(null);
        }
    }
}
