namespace LiteGame.Battle.Session.Local.Logic.Contracts
{
    /// <summary>
    /// 产品级单人靶场训练控制契约（发布包保留；Dev 作弊面板可复用同一接口）。
    /// </summary>
    public interface IShootingRangeControl
    {
        int BotCount { get; }
        int MaxBots { get; }
        bool BotsCanFire { get; }
        bool InfiniteAmmo { get; }
        bool NoDeath { get; }

        bool SpawnBot();
        int ClearBots();
        void SetBotsCanFire(bool enabled);
        void SetInfiniteAmmo(bool enabled);
        void SetNoDeath(bool enabled);
        void RefillPlayer();
        void TriggerProtection(float seconds = 5f);
        void ResetRange();

        /// <summary>获取玩家指定武器槽（0=主槽 / 1=副槽）当前武器名。</summary>
        string GetSlotWeaponLabel(int weaponSlot) => string.Empty;

        /// <summary>靶场循环切换玩家指定武器槽（0=主槽 / 1=副槽）的枪型（保持 2 槽装备制）。</summary>
        void CycleSlotWeapon(int weaponSlot) { }
    }
}
