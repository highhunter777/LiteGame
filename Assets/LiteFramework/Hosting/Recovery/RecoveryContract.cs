using System;
using System.Threading;
using Cysharp.Threading.Tasks;
using LiteFramework.Core.Errors;

namespace LiteFramework.Hosting.Recovery
{
    /// <summary>
    /// 恢复动作的实现端口（由装配点注入；执行器只调用、不实现）。
    /// </summary>
    public interface IRecoveryActions
    {
        /// <summary>导出诊断（错误原因 + 环境事实）；返回导出位置或 null（仅日志）。</summary>
        UniTask<string> ExportDiagnosticsAsync(string reason, CancellationToken ct);

        /// <summary>安全退出（编辑器内通常为 no-op/仅日志，由实现决定）。</summary>
        UniTask ExitAsync(CancellationToken ct);

        /// <summary>
        /// 清受控内容缓存（下载产物 + 激活记录回退 builtin；内置包根不动）。
        /// 返回 true = 已清理（重启后以内置/重新下载内容启动）；false = 未接实现或清理失败（已记日志）。
        /// </summary>
        UniTask<bool> ClearContentCacheAsync(CancellationToken ct);
    }

    /// <summary>
    /// 恢复策略（有界重试）：次数上限 + 指数退避。值由装配点给，不在执行器里写死。
    /// </summary>
    public sealed class RecoveryPolicy
    {
        /// <summary>默认：3 次尝试、200ms 起、×2 退避、2s 封顶。</summary>
        public static RecoveryPolicy Default { get; } = new RecoveryPolicy();

        public RecoveryPolicy(
            int maxAttempts = 3,
            TimeSpan? initialDelay = null,
            TimeSpan? maxDelay = null,
            double backoffFactor = 2.0)
        {
            if (maxAttempts < 1) throw new ArgumentOutOfRangeException(nameof(maxAttempts), "至少 1 次尝试");
            if (backoffFactor < 1.0) throw new ArgumentOutOfRangeException(nameof(backoffFactor), "退避系数不得小于 1");
            TimeSpan initial = initialDelay ?? TimeSpan.FromMilliseconds(200);
            TimeSpan max = maxDelay ?? TimeSpan.FromSeconds(2);
            if (initial <= TimeSpan.Zero) throw new ArgumentOutOfRangeException(nameof(initialDelay), "初始退避必须为正");
            if (max < initial) throw new ArgumentOutOfRangeException(nameof(maxDelay), "封顶不得小于初始退避");

            MaxAttempts = maxAttempts;
            InitialDelay = initial;
            MaxDelay = max;
            BackoffFactor = backoffFactor;
        }

        public int MaxAttempts { get; }

        public TimeSpan InitialDelay { get; }

        public TimeSpan MaxDelay { get; }

        public double BackoffFactor { get; }

        /// <summary>第 <paramref name="attempt"/> 次失败后的退避（attempt 从 1 起：initial × factor^(attempt-1)，封顶）。</summary>
        public TimeSpan DelayFor(int attempt)
        {
            if (attempt < 1) throw new ArgumentOutOfRangeException(nameof(attempt));
            double ms = InitialDelay.TotalMilliseconds * Math.Pow(BackoffFactor, attempt - 1);
            if (ms > MaxDelay.TotalMilliseconds) ms = MaxDelay.TotalMilliseconds;
            return TimeSpan.FromMilliseconds(ms);
        }
    }

    /// <summary>恢复动作（当前能力集；Recoverable 的“清受控缓存”在执行器内升级执行，不改映射表；
    /// “重新登录”走会话路径的账号重入单点，不占启动错误动作）。</summary>
    public enum RecoveryAction
    {
        /// <summary>有界重试。</summary>
        Retry = 0,

        /// <summary>阻断（提示用户；无副作用）。</summary>
        Block = 1,

        /// <summary>导出诊断后阻断。</summary>
        ExportAndBlock = 2,

        /// <summary>导出诊断后安全退出。</summary>
        ExportAndExit = 3,
    }

    /// <summary>恢复结果。</summary>
    public enum RecoveryResult
    {
        /// <summary>重试成功。</summary>
        Recovered = 0,

        /// <summary>重试次数耗尽，仍未成功。</summary>
        Exhausted = 1,

        /// <summary>阻断（需要用户/运维动作，不自动重试）。</summary>
        Blocked = 2,

        /// <summary>致命（已导出诊断；退出动作由实现执行）。</summary>
        Fatal = 3,

        /// <summary>取消（不是错误）。</summary>
        Canceled = 4,
    }

    /// <summary>一次恢复处理的结果（错误页/诊断只消费它，不自行拼错误码）。</summary>
    public sealed class RecoveryOutcome
    {
        public RecoveryResult Result { get; private set; }

        public ErrorKind Kind { get; private set; }

        public RecoveryAction Action { get; private set; }

        public int Attempts { get; private set; }

        public string Operation { get; private set; }

        public string Message { get; private set; }

        /// <summary>是否已恢复（调用方可继续原流程）。</summary>
        public bool Recovered => Result == RecoveryResult.Recovered;

        /// <summary>是否必须阻断（错误页展示 + 不继续）。</summary>
        public bool Blocked => Result == RecoveryResult.Blocked || Result == RecoveryResult.Exhausted;

        internal static RecoveryOutcome Of(
            RecoveryResult result, ErrorKind kind, RecoveryAction action, int attempts, string operation, string message)
            => new RecoveryOutcome
            {
                Result = result,
                Kind = kind,
                Action = action,
                Attempts = attempts,
                Operation = operation,
                Message = message,
            };
    }
}
