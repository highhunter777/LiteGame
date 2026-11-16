namespace LiteFramework.Core.Logging
{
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
}
