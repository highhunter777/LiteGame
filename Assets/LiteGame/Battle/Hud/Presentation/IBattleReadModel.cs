namespace LiteGame.Battle.Hud.Presentation
{
    /// <summary>本地玩家读取事实（HUD 血条/弹药）。</summary>
    public readonly struct BattleLocalPlayerFacts
    {
        /// <summary>当前生命值。</summary>
        public readonly int Hp;

        /// <summary>已选武器槽（-1 = 未装备）。</summary>
        public readonly int WeaponSlot;

        /// <summary>弹匣余弹（未装备 = 0）。</summary>
        public readonly int MagAmmo;

        /// <summary>剩余备弹（未装备 = 0）。</summary>
        public readonly int ReserveAmmo;

        /// <summary>是否换弹中。</summary>
        public readonly bool Reloading;

        public BattleLocalPlayerFacts(int hp, int weaponSlot, int magAmmo, int reserveAmmo, bool reloading)
        {
            Hp = hp;
            WeaponSlot = weaponSlot;
            MagAmmo = magAmmo;
            ReserveAmmo = reserveAmmo;
            Reloading = reloading;
        }
    }

    /// <summary>参赛玩家读取事实（排行榜一行）。</summary>
    public readonly struct BattlePlayerFacts
    {
        /// <summary>实体 Id（局内唯一）。</summary>
        public readonly long Id;

        /// <summary>击杀数。</summary>
        public readonly int Kills;

        public BattlePlayerFacts(long id, int kills)
        {
            Id = id;
            Kills = kills;
        }
    }

    /// <summary>本地阵亡等待事实（复活面板）。</summary>
    public readonly struct BattleRespawnFacts
    {
        /// <summary>本地是否阵亡（表现侧死亡锁存——预测态判据）。</summary>
        public readonly bool Dead;

        /// <summary>距复活的剩余逻辑帧（≤0 = 已可复活；Dead=false 时无意义）。</summary>
        public readonly int RemainingFrames;

        /// <summary>复活保护期是否生效（端点不含）。</summary>
        public readonly bool Protected;

        public BattleRespawnFacts(bool dead, int remainingFrames, bool protectedNow)
        {
            Dead = dead;
            RemainingFrames = remainingFrames;
            Protected = protectedNow;
        }
    }

    /// <summary>对局时钟读取事实（局时倒计时）。</summary>
    public readonly struct BattleMatchClockFacts
    {
        /// <summary>对局阶段（<c>MatchPhase</c>：0=未托管 1=进行 2=已结束）。</summary>
        public readonly int Phase;

        /// <summary>剩余逻辑帧（0 = 不限时或已归零）。</summary>
        public readonly int RemainingFrames;

        public BattleMatchClockFacts(int phase, int remainingFrames)
        {
            Phase = phase;
            RemainingFrames = remainingFrames;
        }
    }

    /// <summary>本地死斗局内选枪窗口与配装记忆事实（武器选择浮层与 HUD 提示条）。</summary>
    public readonly struct BattleLoadoutFacts
    {
        public readonly bool CanChange;
        public readonly int RemainingFrames;
        public readonly bool IsWarmup;
        public readonly bool IsDead;
        public readonly int PrimaryWeaponId;
        public readonly int SecondaryWeaponId;

        public BattleLoadoutFacts(bool canChange, int remainingFrames, bool isWarmup, bool isDead,
            int primaryWeaponId, int secondaryWeaponId)
        {
            CanChange = canChange;
            RemainingFrames = remainingFrames;
            IsWarmup = isWarmup;
            IsDead = isDead;
            PrimaryWeaponId = primaryWeaponId;
            SecondaryWeaponId = secondaryWeaponId;
        }
    }

    /// <summary>
    /// 对局只读事实端口（路线图 M0 接缝 2 / M2）：表现层（HUD/排行/击杀提示/复活面板）只经本端口取事实， 不直读 WorldState 的槽位数组布局——测试可注入替身。
    /// </summary>
    public interface IBattleReadModel
    {
        /// <summary>当前帧号（读取快照的时间轴）。</summary>
        int Frame { get; }

        /// <summary>本地实体 Id（0 = 尚未对齐）。</summary>
        long LocalEntityId { get; }

        /// <summary>本地玩家事实；未对齐/未解析 = false（调用方如实收起面板）。</summary>
        bool TryGetLocalPlayer(out BattleLocalPlayerFacts local);

        /// <summary>本地阵亡等待事实；未对齐/未解析 = false（调用方如实收起面板）。</summary>
        bool TryGetLocalRespawn(out BattleRespawnFacts respawn);

        /// <summary>对局时钟事实（预测态 <c>Match.Phase/Timer</c>）；无 Sim = false（调用方如实隐藏）。</summary>
        bool TryGetMatchClock(out BattleMatchClockFacts clock);

        /// <summary>本地死斗局内选枪事实（与 Sim <c>WeaponSystem.CanChangeLoadout</c> 同源）。</summary>
        bool TryGetLocalLoadout(out BattleLoadoutFacts loadout)
        {
            loadout = default;
            return false;
        }

        /// <summary>参赛玩家数（读取即刷新规范序）。</summary>
        int PlayerCount { get; }

        /// <summary>按规范序（EntityId 升序）取第 <paramref name="index"/> 个玩家。</summary>
        bool TryGetPlayerAt(int index, out BattlePlayerFacts player);

        /// <summary>团队模式标记（0 = FFA）。</summary>
        int TeamMode { get; }

        /// <summary>团队比分（FFA 下无意义）。</summary>
        int TeamScore { get; }

        /// <summary>UI 显示名（身份占位单源；真名字归 Profile）。</summary>
        string DisplayName(long entityId);
    }
}
