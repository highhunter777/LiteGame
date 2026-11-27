namespace LiteSim.World
{
    /// <summary>
    /// 实体局内私有配装记忆（粗粒度 SoA 私有表：<c>WorldState.Loadouts[slot]</c>）。
    /// 经本人私有快照同步，复活时保留；存 <c>weaponDefId + 1</c>，0 表示未指定（回落表默认）。
    /// </summary>
    public partial struct EntityLoadoutState
    {
        [StateLayer(StateLayer.Private)]
        public int PrimaryWeaponId;

        [StateLayer(StateLayer.Private)]
        public int SecondaryWeaponId;

        /// <summary>读取指定槽位已记忆的武器定义 Id（未设置时返回 false，调用方回落表默认）。</summary>
        public bool TryGetWeaponId(int weaponSlot, out int weaponDefId)
        {
            int encoded = weaponSlot == 0 ? PrimaryWeaponId
                : (weaponSlot == 1 ? SecondaryWeaponId : 0); // lint-allow R3（整型槽位）
            if (encoded > 0)
            {
                weaponDefId = encoded - 1;
                return true;
            }
            weaponDefId = -1;
            return false;
        }

        /// <summary>记录指定槽位的本局配装（仅槽 0 主武器 / 槽 1 副武器可记忆）。</summary>
        public void SetWeaponId(int weaponSlot, int weaponDefId)
        {
            int encoded = weaponDefId >= 0 ? weaponDefId + 1 : 0;
            if (weaponSlot == 0) PrimaryWeaponId = encoded;       // lint-allow R3（整型槽位）
            else if (weaponSlot == 1) SecondaryWeaponId = encoded; // lint-allow R3（整型槽位）
        }
    }
}
