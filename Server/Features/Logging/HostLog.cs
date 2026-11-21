using System;
using System.Text;

namespace Server.Features.Logging
{
    /// <summary>
    /// 宿主日志口（P4"结构化日志层"）：把宿主逻辑里的 <c>Console.WriteLine</c> 直落收成一条窄接缝。
    /// </summary>
    public static class HostLog
    {
        /// <summary>日志级别（三档够用：正常信息 / 显式拒绝与降级 / 已吸收的错误）。</summary>
        public enum Level
        {
            Info = 0,
            Warn = 1,
            Error = 2,
        }

        /// <summary>
        /// 日志出口（<c>(级别, 区域, 文本)</c>）。缺省 null = 落 Console；
        /// 测试/嵌入式宿主可接管（例如收进列表，断言"该报的报了/不该报的没报"）。
        /// </summary>
        public static Action<Level, string, string> Sink;

        private const int RecentCapacity = 256;
        private static readonly string[] RecentLines = new string[RecentCapacity];
        private static readonly object RecentGate = new object();
        private static int _recentStart;
        private static int _recentCount;

        public static void Info(string area, string message) => Emit(Level.Info, area, message);

        public static void Warn(string area, string message) => Emit(Level.Warn, area, message);

        public static void Error(string area, string message) => Emit(Level.Error, area, message);

        /// <summary>
        /// 逐字输出一行，**不加级别/区域前缀**。供启动横幅与运维审计行使用——
        /// 这些行的可见文本是部署契约与排障证据，不得被日志门面改写。
        /// 仍进环形缓冲（诊断现场包可见），Sink 被接管时同样透传。
        /// </summary>
        public static void Raw(string line)
            => EmitLine(line ?? string.Empty, Level.Info, null, line);

        /// <summary>最近日志尾（现场包用；按写入顺序，最多 maxLines 行）。</summary>
        public static string RecentTail(int maxLines)
        {
            if (maxLines <= 0) return string.Empty;
            lock (RecentGate)
            {
                int count = Math.Min(maxLines, _recentCount);
                var sb = new StringBuilder();
                for (int i = _recentCount - count; i < _recentCount; i++)
                {
                    int index = (_recentStart + i) % RecentCapacity;
                    if (sb.Length > 0) sb.Append('\n');
                    sb.Append(RecentLines[index] ?? string.Empty);
                }
                return sb.ToString();
            }
        }

        private static void Emit(Level level, string area, string message)
            => EmitLine("[" + LevelName(level) + "][" + (area ?? "-") + "] " + message,
                        level, area, message);

        private static void EmitLine(string line, Level level = Level.Info, string area = null,
            string message = null)
        {
            lock (RecentGate)
            {
                int index = (_recentStart + _recentCount) % RecentCapacity;
                RecentLines[index] = line;
                if (_recentCount < RecentCapacity) _recentCount++;
                else _recentStart = (_recentStart + 1) % RecentCapacity;
            }

            Action<Level, string, string> sink = Sink;
            if (sink != null)
            {
                sink(level, area, message ?? line);
                return;
            }
            Console.WriteLine(line);
        }

        private static string LevelName(Level level)
        {
            switch (level)
            {
                case Level.Warn: return "WARN";
                case Level.Error: return "ERROR";
                default: return "INFO";
            }
        }
    }
}
