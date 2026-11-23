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
    /// 单项健康探针：健康确认至少覆盖候选 ConfigSnapshot、程序集、全量表、关键 UI/入口及其资源。
    /// </summary>
    public interface IHealthProbe
    {
        /// <summary>探针名（诊断/失败定位；不含凭据）。</summary>
        string Name { get; }

        /// <summary>检查候选；返回 null/空 = 健康，否则为失败说明。</summary>
        UniTask<string> CheckAsync(ReleaseManifest candidate, CancellationToken ct = default);
    }

    /// <summary>
    /// 候选内容健康确认端口：健康确认至少覆盖候选 ConfigSnapshot、程序集、全量表、关键 UI/入口及其资源。
    /// </summary>
    public interface ICandidateHealthCheck
    {
        /// <summary>对**已校验通过**的候选做健康确认；返回失败说明（null/空 = 健康）。</summary>
        UniTask<string> CheckAsync(ReleaseManifest candidate, CancellationToken ct = default);
    }


    /// <summary>
    /// 健康确认聚合。
    /// </summary>
    public sealed class CompositeHealthCheck : ICandidateHealthCheck
    {
        private readonly List<IHealthProbe> _probes = new List<IHealthProbe>();

        /// <summary>已登记探针数（诊断/装配断言）。</summary>
        public int ProbeCount => _probes.Count;

        public CompositeHealthCheck(params IHealthProbe[] probes)
        {
            if (probes != null)
            {
                foreach (IHealthProbe p in probes)
                    if (p != null) _probes.Add(p);
            }
        }

        /// <summary>追加探针（装配期；返回自身便于链式）。</summary>
        public CompositeHealthCheck Add(IHealthProbe probe)
        {
            if (probe != null) _probes.Add(probe);
            return this;
        }

        /// <summary>
        /// 逐项检查。
        /// </summary>
        public async UniTask<string> CheckAsync(ReleaseManifest candidate, CancellationToken ct = default)
        {
            if (_probes.Count == 0)
                return "无健康探针——不得在未确认任何覆盖项的情况下声称健康";

            var failures = new List<string>();
            foreach (IHealthProbe probe in _probes)
            {
                if (ct.IsCancellationRequested) return "健康检查已取消";

                string reason;
                try
                {
                    reason = await probe.CheckAsync(candidate, ct);
                }
                catch (OperationCanceledException)
                {
                    return "健康检查已取消";
                }
                catch (Exception ex)
                {
                    // 探针缺陷按不健康处理，且带上类型便于定位。
                    reason = $"{probe.Name}：探针异常 {ex.GetType().Name}：{ex.Message}";
                }

                if (!string.IsNullOrEmpty(reason))
                    failures.Add($"{probe.Name}：{reason}");
            }

            return failures.Count == 0 ? null : string.Join(" | ", failures);
        }
    }

    /// <summary>
    /// 候选配置健康探针（《热更与内容发布专项设计》§8"健康确认至少覆盖候选 ConfigSnapshot…"； §11"候选先解析与验证，再构造不可变 Snapshot"）。
    /// </summary>
    public sealed class CandidateConfigHealthProbe : IHealthProbe
    {
        private readonly string _candidateRoot;
        private readonly Func<ReleaseManifest, IReadOnlyList<string>> _configPaths;
        private readonly IFileStore _files;
        private readonly IJsonCodec _json;

        public string Name => "candidate-config";

        /// <param name="candidateRoot">候选根（IFileStore 相对路径）。</param>
        /// <param name="configPaths">清单 → 配置文件的相对路径集合（装配点注入——哪些文件是配置属发布约定）。</param>
        public CandidateConfigHealthProbe(string candidateRoot,
            Func<ReleaseManifest, IReadOnlyList<string>> configPaths, IJsonCodec json, IFileStore files = null)
        {
            _candidateRoot = ReleaseLayout.RequireCandidateRoot(candidateRoot, nameof(candidateRoot));
            _configPaths = configPaths ?? throw new ArgumentNullException(nameof(configPaths));
            _files = files ?? throw new System.ArgumentNullException(nameof(files), "IFileStore 未注入");
            _json = json ?? throw new ArgumentNullException(nameof(json));
        }

        public UniTask<string> CheckAsync(ReleaseManifest candidate, CancellationToken ct = default)
        {
            if (candidate == null) return UniTask.FromResult("候选为空");

            IReadOnlyList<string> paths = _configPaths(candidate);
            if (paths == null || paths.Count == 0)
                return UniTask.FromResult<string>(null);     // 本发布无配置产物 = 无需检查

            var problems = new List<string>();
            foreach (string rel in paths)
            {
                if (ct.IsCancellationRequested) return UniTask.FromResult("配置健康检查已取消");

                byte[] bytes = _files.ReadAllBytes(_candidateRoot + "/" + rel);
                if (bytes == null || bytes.Length == 0)
                {
                    problems.Add($"{rel}：缺失或为空");
                    continue;
                }

                // JSON 产物做结构校验；其余格式（Luban 二进制表字节等）只保证存在且非空——
                // 反序列化校验归运行时加载器（ConfigService），探针不重复 JSON 解析假设。
                if (rel.EndsWith(".json", StringComparison.Ordinal))
                {
                    string json = System.Text.Encoding.UTF8.GetString(bytes);
                    string shape = CheckShape(json);
                    if (shape != null) problems.Add($"{rel}：{shape}");
                }
            }

            return UniTask.FromResult(problems.Count == 0 ? null : string.Join(" | ", problems));
        }

        /// <summary>可解析性 + 根形态。返回 null = 合格。</summary>
        private string CheckShape(string json)
        {
            if (string.IsNullOrWhiteSpace(json)) return "内容为空";
            if (!_json.TryParse(json, out IJsonNode node)) return "解析失败：JSON 无法解析";
            return node.Kind == JsonValueKind.Array || node.Kind == JsonValueKind.Object
                ? null : "根节点不是数组或对象（裸标量不是合法配置产物）";
        }
    }
}
