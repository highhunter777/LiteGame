using LiteGame.Battle.Session.Local.Logic.Contracts;
namespace LiteGame.Battle.Session.Local.Logic
{
    /// <summary>发布形态的本地测试钩子：全关空实现（写入丢弃、读取恒默认），不产生任何测试副作用。</summary>
    internal sealed class NullLocalTestHooks : ILocalTestHooks
    {
        public static readonly NullLocalTestHooks Instance = new NullLocalTestHooks();

        private NullLocalTestHooks() { }

        public bool Active { get => false; set { } }
        public bool BotFrozen { get => false; set { } }
        public bool BotInfiniteHp { get => false; set { } }
        public bool BotResetRequested { get => false; set { } }
        public bool TeleportDispatch { get => false; set { } }
    }
}
