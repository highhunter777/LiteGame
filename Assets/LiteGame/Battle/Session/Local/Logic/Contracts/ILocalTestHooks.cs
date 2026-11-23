namespace LiteGame.Battle.Session.Local.Logic.Contracts
{
    /// <summary>
    /// 内服规则播种的宿主标记。
    /// </summary>
    public interface ILocalTestHooks
    {
        /// <summary>本地测试模式进行中（宿主循环据此执行钩子）。</summary>
        bool Active { get; set; }

        /// <summary>bot 冻结：权威侧每帧回写补位席位位置。</summary>
        bool BotFrozen { get; set; }

        /// <summary>bot 无限生命：权威侧每帧回满补位席位。</summary>
        bool BotInfiniteHp { get; set; }

        /// <summary>重置假人：权威侧执行一次（消费即清）。</summary>
        bool BotResetRequested { get; set; }

        /// <summary>进局时清除的传送分发标记。</summary>
        bool TeleportDispatch { get; set; }
    }
}
