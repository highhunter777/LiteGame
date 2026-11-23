namespace LiteFramework.Core.Command
{
    /// <summary>命令注册时的权限与发现描述；注册后不再变化。</summary>
    public sealed class CommandOptions
    {
        public bool GmOnly { get; }
        public string Description { get; }

        public CommandOptions(bool gmOnly = false, string description = null)
        {
            GmOnly = gmOnly;
            Description = description;
        }
    }
}
