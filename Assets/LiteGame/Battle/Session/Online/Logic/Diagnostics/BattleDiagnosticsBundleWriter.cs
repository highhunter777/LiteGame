using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using LiteFramework.Core.Diagnostics;

namespace LiteGame.Battle.Session.Online.Logic.Diagnostics
{
    /// <summary>客户端现场包请求（纯数据；调用方负责从 Unity 侧取日志/路径）。</summary>
    public sealed class BattleDiagnosticsBundleRequest
    {
        public string Reason { get; set; }
        public string MatchId { get; set; }
        public string RoomId { get; set; }
        public int Frame { get; set; }
        public long LocalEntityId { get; set; }
        public int ReconcileCount { get; set; }
        public string BuildHash { get; set; }
        public uint ConfigDigest { get; set; }
        public string Platform { get; set; }
        public string AppVersion { get; set; }
        public IReadOnlyList<string> RecentLogs { get; set; }
        public string PlayerLogTail { get; set; }
        public string ExtraJson { get; set; }
    }

    /// <summary>
    /// 对局现场包策略：manifest/mismatch 材料、日志预算与按局配额。
    /// 同对局限频/限量；写盘失败返回 null，不反噬对局。
    /// </summary>
    public sealed class BattleDiagnosticsBundleWriter
    {
        private const int SchemaVersion = 1;
        private const int MinFileBudgetBytes = 256;

        private readonly DiagnosticsBundleWriter _writer;
        private readonly object _gate = new object();
        private readonly int _maxBundlesPerMatch;
        private readonly TimeSpan _minInterval;
        private readonly long _maxBytes;
        private readonly Dictionary<string, MatchBucket> _buckets = new Dictionary<string, MatchBucket>(StringComparer.Ordinal);

        private sealed class MatchBucket
        {
            public int Count;
            public DateTime LastUtc;
        }

        public BattleDiagnosticsBundleWriter(string rootDirectory, int maxBundlesPerMatch = 3,
            TimeSpan? minInterval = null, long maxBytes = 2L * 1024 * 1024)
        {
            if (string.IsNullOrWhiteSpace(rootDirectory))
                throw new ArgumentException("现场包根目录必填", nameof(rootDirectory));
            if (maxBundlesPerMatch <= 0) throw new ArgumentOutOfRangeException(nameof(maxBundlesPerMatch));
            if (maxBytes <= 0) throw new ArgumentOutOfRangeException(nameof(maxBytes));

            _writer = new DiagnosticsBundleWriter(rootDirectory);
            _maxBundlesPerMatch = maxBundlesPerMatch;
            _minInterval = minInterval ?? TimeSpan.FromSeconds(30);
            _maxBytes = maxBytes;
        }

        /// <summary>限频/限量检查（不消费配额；供调用方在组装高成本请求前提前返回）。</summary>
        public bool CanAccept(string matchId)
        {
            lock (_gate)
            {
                string key = matchId ?? string.Empty;
                if (!_buckets.TryGetValue(key, out MatchBucket bucket)) return true;
                if (bucket.Count >= _maxBundlesPerMatch) return false;
                if (bucket.Count > 0 && _minInterval > TimeSpan.Zero && DateTime.UtcNow - bucket.LastUtc < _minInterval)
                    return false;
                return true;
            }
        }

        public string Write(BattleDiagnosticsBundleRequest request)
        {
            if (request == null) throw new ArgumentNullException(nameof(request));
            lock (_gate)
            {
                DateTime now = DateTime.UtcNow;
                if (!TryAcquire(request.MatchId ?? string.Empty, now)) return null;
                try
                {
                    int fileBudget = Math.Max(MinFileBudgetBytes, (int)Math.Min(int.MaxValue, _maxBytes / 4));
                    var files = new List<DiagnosticsTextFile>
                    {
                        new DiagnosticsTextFile("log-recent.txt", JoinLogs(request.RecentLogs, fileBudget)),
                        new DiagnosticsTextFile("player-log-tail.txt", TruncateTail(request.PlayerLogTail, fileBudget)),
                        new DiagnosticsTextFile("mismatch.json", BuildMismatchJson(request, now)),
                    };
                    if (!string.IsNullOrEmpty(request.ExtraJson))
                        files.Add(new DiagnosticsTextFile("extra.txt", request.ExtraJson));
                    files.Add(new DiagnosticsTextFile("manifest.json", BuildManifestJson(request, now)));
                    return _writer.Write(request.Reason, now, files);
                }
                catch
                {
                    return null;
                }
            }
        }

        private bool TryAcquire(string matchKey, DateTime now)
        {
            if (!_buckets.TryGetValue(matchKey, out MatchBucket bucket))
            {
                bucket = new MatchBucket();
                _buckets[matchKey] = bucket;
            }
            if (bucket.Count >= _maxBundlesPerMatch) return false;
            if (bucket.Count > 0 && _minInterval > TimeSpan.Zero && now - bucket.LastUtc < _minInterval)
                return false;

            bucket.Count++;
            bucket.LastUtc = now;
            return true;
        }

        private static string JoinLogs(IReadOnlyList<string> logs, int budget)
        {
            if (logs == null || logs.Count == 0) return string.Empty;
            var sb = new StringBuilder(Math.Min(budget, 4096));
            for (int i = 0; i < logs.Count; i++)
            {
                if (i > 0) sb.Append('\n');
                sb.Append(logs[i] ?? string.Empty);
            }
            return TruncateTail(sb.ToString(), budget);
        }

        private static string TruncateTail(string text, int budget)
        {
            if (string.IsNullOrEmpty(text)) return string.Empty;
            return text.Length <= budget ? text : text.Substring(text.Length - budget);
        }

        private string BuildManifestJson(BattleDiagnosticsBundleRequest request, DateTime now)
        {
            var sb = new StringBuilder(512);
            sb.Append('{');
            AppendNumber(sb, "schemaVersion", SchemaVersion, first: true);
            AppendString(sb, "capturedAtUtc", now.ToString("O", CultureInfo.InvariantCulture));
            AppendString(sb, "reason", request.Reason);
            AppendString(sb, "matchId", request.MatchId);
            AppendString(sb, "roomId", request.RoomId);
            AppendNumber(sb, "frame", request.Frame);
            AppendNumber(sb, "localEntityId", request.LocalEntityId);
            AppendNumber(sb, "reconcileCount", request.ReconcileCount);
            AppendString(sb, "buildHash", request.BuildHash);
            AppendNumber(sb, "configDigest", request.ConfigDigest);
            AppendString(sb, "platform", request.Platform);
            AppendString(sb, "appVersion", request.AppVersion);
            AppendString(sb, "files", string.IsNullOrEmpty(request.ExtraJson)
                ? "manifest.json,log-recent.txt,player-log-tail.txt,mismatch.json"
                : "manifest.json,log-recent.txt,player-log-tail.txt,mismatch.json,extra.txt");
            sb.Append('}');
            return sb.ToString();
        }

        private static string BuildMismatchJson(BattleDiagnosticsBundleRequest request, DateTime now)
        {
            var sb = new StringBuilder(256);
            sb.Append('{');
            AppendNumber(sb, "frame", request.Frame, first: true);
            AppendString(sb, "reason", request.Reason);
            AppendString(sb, "matchId", request.MatchId);
            AppendString(sb, "roomId", request.RoomId);
            AppendNumber(sb, "localEntityId", request.LocalEntityId);
            AppendNumber(sb, "reconcileCount", request.ReconcileCount);
            AppendString(sb, "capturedAtUtc", now.ToString("O", CultureInfo.InvariantCulture));
            sb.Append('}');
            return sb.ToString();
        }

        private static void AppendNumber(StringBuilder sb, string name, long value, bool first = false)
        {
            if (!first) sb.Append(',');
            JsonText.AppendQuoted(sb, name);
            sb.Append(':').Append(value.ToString(CultureInfo.InvariantCulture));
        }

        private static void AppendString(StringBuilder sb, string name, string value)
        {
            sb.Append(',');
            JsonText.AppendQuoted(sb, name);
            sb.Append(':');
            JsonText.AppendQuoted(sb, value ?? string.Empty);
        }
    }
}
