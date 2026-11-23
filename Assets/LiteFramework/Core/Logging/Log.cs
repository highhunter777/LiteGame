using System;
using System.Collections.Generic;
using System.Collections;

namespace LiteFramework.Core.Logging
{
    /// <summary>
    /// 日志端口（B0）：等级门、写记录、作用域上下文。
    /// </summary>
    public interface ILog
    {
        bool IsEnabled(LogLevel level);
        void Write(LogLevel level, LogTag tag, string message, Exception exception = null);
        IDisposable BeginScope(in LogScope scope);

        IReadOnlyList<LogEntry> Recent { get; }
        int ErrorCount { get; }
        string CurrentSessionId { get; }

        IDisposable BindContextProvider(Func<LogFields> provider);

        void SetHelper(ILogHelper helper);
        void SetSink(ILogSink sink);
        void SetOutputLevel(LogLevel min);
    }

    public enum LogLevel 
    {
        Info, Warning, Error, Fatal
    }

    public interface ILogHelper 
    {
        void Log(LogLevel level, string message); 
    }

    /// <summary>
    /// 结构化日志出口（可选）。
    /// </summary>
    public interface ILogSink
    {
        /// <summary>接收一条已入环形缓冲的日志（含会话/对局/帧/席位关联字段）。</summary>
        void Write(in LogEntry entry);
    }

    /// <summary>异步流日志上下文；null 会话沿用外层，字段按名称覆盖外层。</summary>
    public readonly struct LogScope
    {
        public readonly string SessionId;
        public readonly LogFields Fields;

        public LogScope(string sessionId = null, LogFields fields = null)
        {
            SessionId = sessionId;
            Fields = fields;
        }
    }

    /// <summary>稳定日志类别；产品可定义自己的只读词表。</summary>
    public readonly struct LogTag : IEquatable<LogTag>
    {
        private readonly string _name;
        public string Name => _name ?? string.Empty;
        public static readonly LogTag None = default;
        public static readonly LogTag Anim = new LogTag("Anim");
        public static readonly LogTag Audio = new LogTag("Audio");
        public static readonly LogTag Bootstrap = new LogTag("Bootstrap");
        public static readonly LogTag Command = new LogTag("Command");
        public static readonly LogTag Content = new LogTag("Content");
        public static readonly LogTag Entity = new LogTag("Entity");
        public static readonly LogTag Event = new LogTag("Event");
        public static readonly LogTag FileSystem = new LogTag("FileSystem");
        public static readonly LogTag GameEntry = new LogTag("GameEntry");
        public static readonly LogTag MainThreadDispatcher = new LogTag("MainThreadDispatcher");
        public static readonly LogTag Procedure = new LogTag("Procedure");
        public static readonly LogTag SafeCall = new LogTag("SafeCall");
        public static readonly LogTag Scene = new LogTag("Scene");
        public static readonly LogTag Setting = new LogTag("Setting");
        public static readonly LogTag SubscriptionBag = new LogTag("SubscriptionBag");
        public static readonly LogTag Task = new LogTag("Task");
        public static readonly LogTag UI = new LogTag("UI");
        public static readonly LogTag Vfx = new LogTag("Vfx");

        public LogTag(string name)
        {
            if (string.IsNullOrWhiteSpace(name)) throw new ArgumentException("类别名称不能为空", nameof(name));
            _name = name;
        }

        public bool Equals(LogTag other) => string.Equals(Name, other.Name, StringComparison.Ordinal);
        public override bool Equals(object obj) => obj is LogTag other && Equals(other);
        public override int GetHashCode() => StringComparer.Ordinal.GetHashCode(Name);
        public override string ToString() => Name;
        public static bool operator ==(LogTag left, LogTag right) => left.Equals(right);
        public static bool operator !=(LogTag left, LogTag right) => !left.Equals(right);
    }

    public static partial class Log
    {
        public static string TagName(LogTag tag) => tag.Name;
    }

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
