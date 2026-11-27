using LiteSim.Determinism;

namespace LiteSim.World
{
    /// <summary>
    /// 实体纯公共热表行（粗粒度 SoA 热表：<c>WorldState.Entities[slot]</c>）。
    /// 全字段均为 <see cref="StateLayer.Public"/>，供射线判定、AOI 与快照高频扫描；内部态归 <see cref="EntityInternalState"/>，私有配装归 <see cref="EntityLoadoutState"/>。
    /// </summary>
    public partial struct EntityState
    {
        /// <summary>稳定 Id：低 16 位 slotIndex | 高 48 位 version；0 = 无效。</summary>
        [StateLayer(StateLayer.Public)]
        public long Id;

        /// <summary>位置（y 轴向上）。</summary>
        [StateLayer(StateLayer.Public, flatten: new[] { "X", "Y", "Z" })]
        public SimVector3 Pos;

        /// <summary>速度。</summary>
        [StateLayer(StateLayer.Public, flatten: new[] { "X", "Y", "Z" })]
        public SimVector3 Vel;

        /// <summary>朝向（XZ 平面，弧度）。</summary>
        [StateLayer(StateLayer.Public)]
        public float Yaw;

        [StateLayer(StateLayer.Public, sticky: true)]
        public int Hp;

        /// <summary>实体标志位（见 <see cref="EntityFlags"/>）。</summary>
        [StateLayer(StateLayer.Public)]
        public uint Flags;

        /// <summary>护盾公开投影值。</summary>
        [StateLayer(StateLayer.Public, sticky: true)]
        public int Shield;

        /// <summary>击杀数。</summary>
        [StateLayer(StateLayer.Public, sticky: true)]
        public int Kills;

        /// <summary>死亡数。</summary>
        [StateLayer(StateLayer.Public, sticky: true)]
        public int Deaths;

        /// <summary>当前装备武器槽（-1 = 未装备）。</summary>
        [StateLayer(StateLayer.Public)]
        public int SelectedWeapon;

        /// <summary>当前手持武器定义 Id（供远端渲染外观）。</summary>
        [StateLayer(StateLayer.Public)]
        public int ActiveWeaponDefId;

        /// <summary>开火驻留窗剩余（逻辑帧数；0 = 不在开火态）。</summary>
        [StateLayer(StateLayer.Public, wireType: "uint32")]
        public byte FireStanceFrames;

        /// <summary>尸体期剩余（帧；0 = 不在尸体期）。</summary>
        [StateLayer(StateLayer.Public, wireType: "uint32", sticky: true)]
        public byte CorpseFrames;

        /// <summary>参赛玩家的固定出生点索引。</summary>
        [StateLayer(StateLayer.Public)]
        public int SpawnPointIndex;

        /// <summary>死亡后预定复活帧；0 = 未等待复活。</summary>
        [StateLayer(StateLayer.Public, sticky: true)]
        public int RespawnFrame;

        /// <summary>复活保护截止帧（不含该帧）。</summary>
        [StateLayer(StateLayer.Public, sticky: true)]
        public int InvulnerableUntilFrame;

        /// <summary>当前生命开始帧；历史命中不得作用于复活后的新生命。</summary>
        [StateLayer(StateLayer.Public, sticky: true)]
        public int LifeStartFrame;
    }

    /// <summary><see cref="EntityState.Flags"/> 的位定义。</summary>
    public static class EntityFlags
    {
        public const uint Aiming = 1u << 0;
        public const uint KindItem = 1u << 1;
        public const uint KindProjectile = 1u << 2;
        public const uint KindZone = 1u << 3;
        public const uint Player = 1u << 4;
        public const uint Airborne = 1u << 5;
        public const uint Climbing = 1u << 6;
    }
}
