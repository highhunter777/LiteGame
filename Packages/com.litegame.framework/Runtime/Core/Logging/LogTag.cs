using System;

namespace LiteFramework.Core.Logging
{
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
        public static readonly LogTag Fsm = new LogTag("Fsm");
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
}
