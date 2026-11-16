using System;
using System.Collections.Generic;

namespace LiteFramework.Core.Logging
{
    public readonly struct LogEntry
    {
        public readonly LogLevel Level;
        // 本环境无 Environment.TickCount64(需 .NET Core 3.0+ / Unity 2021+),故用 TickCount。
        public readonly long Tick;       // Environment.TickCount 毫秒采样；显示层负责格式化
        public readonly LogTag Tag;      // 词表见 LogTag；None = 无。Message 不含 tag 前缀——HUD 自行格式化
        public readonly string Message;

        public readonly string SessionId;
        public readonly LogFields Fields;

        public LogEntry(LogLevel level, long tick, LogTag tag, string message,
            string sessionId, LogFields fields = null)
        {
            Level = level; Tick = tick; Tag = tag; Message = message;
            SessionId = sessionId; Fields = fields ?? LogFields.Empty;
        }
    }

    /// <summary>
    /// 日志**兼容门面**（Serilog/NLog 式静态 host）：真实 owner 是 <see cref="ILog"/>/<see cref="LogService"/>。
    /// </summary>
    public static partial class Log
    {
        // 门面兜底实例：记录全部级别（无出口/未安装时只进环形缓冲——测试与引导期可读；
        // 产品由组合根 Install 安装带真实最小级别的 LogService）。
        private static ILog s_log = new LogService(LogLevel.Info);

        /// <summary>当前实例（诊断/测试可直接读；业务不要拿它做服务定位）。</summary>
        public static ILog Current => s_log;

        /// <summary>装配期安装实例（组合根调用一次）；null = 恢复默认实例。</summary>
        public static void Install(ILog log) => s_log = log ?? new LogService(LogLevel.Info);

        public static bool IsEnabled(LogLevel level) => s_log.IsEnabled(level);

        public static IReadOnlyList<LogEntry> Recent => s_log.Recent;
        public static int ErrorCount => s_log.ErrorCount;
        public static string CurrentSessionId => s_log.CurrentSessionId;

        public static void SetHelper(ILogHelper helper) => s_log.SetHelper(helper);
        /// <summary>注入/关闭结构化出口（实现须非阻塞；Log 侧对异常做防御性吞掉，不反噬业务）。</summary>
        public static void SetSink(ILogSink sink) => s_log.SetSink(sink);
        public static void SetOutputLevel(LogLevel min) => s_log.SetOutputLevel(min);

        /// <summary>绑定结构化上下文提供者，释放租约恢复之前的绑定。</summary>
        public static IDisposable BindContextProvider(Func<LogFields> provider) => s_log.BindContextProvider(provider);

        public static IDisposable BeginScope(in LogScope scope) => s_log.BeginScope(scope);

        public static void Info(string message, LogTag tag = default)
            => s_log.Write(LogLevel.Info, tag, message);
        public static void Warning(string message, LogTag tag = default)
            => s_log.Write(LogLevel.Warning, tag, message);
        public static void Error(string message, LogTag tag = default)
            => s_log.Write(LogLevel.Error, tag, message);
        public static void Error(Exception ex, string context = null, LogTag tag = default)
            => s_log.Write(LogLevel.Error, tag, context, ex);
        public static void Fatal(string message, LogTag tag = default)
            => s_log.Write(LogLevel.Fatal, tag, message);
        public static void Fatal(Exception ex, string context = null, LogTag tag = default)
            => s_log.Write(LogLevel.Fatal, tag, context, ex);

        /// <summary>
        /// 复位门面到全新实例（测试/编辑器域重载用；生产不要调）。
        /// 为什么必须有：helper/sink 是进程级设施，PlayMode 引导链注入后会跨用例存活。
        /// </summary>
        public static void ResetForTesting() => s_log = new LogService(LogLevel.Info);
    }
}
