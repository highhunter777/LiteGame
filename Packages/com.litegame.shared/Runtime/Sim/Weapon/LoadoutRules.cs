using LiteSim.World;

namespace LiteSim.Weapon
{
    /// <summary>
    /// 配枪方案校验与入局灌入单源（两端共编）：背包 UI、Meta 保存、Room 首次 Spawn 灌入与局内选枪共用同一套槽位合法性判据。
    /// 无静态可变状态，全部依赖经参数传入。
    /// </summary>
    public static class LoadoutRules
    {
        public const int PresetCount = 5;
        public const int PrimarySlot = 0;
        public const int SecondarySlot = 1;
        public const int MeleeSlot = 2;
        public const int ThrowableSlot = 3;

        /// <summary>判断某武器是否合法归属于指定配枪槽（仅主武器 0 与副武器 1 可配置）。</summary>
        public static bool IsConfigurableSlot(int slot) => slot == PrimarySlot || slot == SecondarySlot;

        /// <summary>校验武器 id 是否在册且 <see cref="WeaponDef.Slot"/> 等于目标槽。</summary>
        public static bool IsValidForSlot(WeaponCatalog table, int slot, int weaponId)
        {
            if (table == null || !IsConfigurableSlot(slot)) return false;
            return table.TryGet(weaponId, out WeaponDef def) && def.Slot == slot;
        }

        /// <summary>解析槽位武器：合法则返回原值，否则回落该槽表默认武器（表缺默认时返回 -1）。</summary>
        public static int ResolveOrDefault(WeaponCatalog table, int slot, int weaponId, out bool fellBack)
        {
            if (IsValidForSlot(table, slot, weaponId))
            {
                fellBack = false;
                return weaponId;
            }
            fellBack = weaponId >= 0;
            if (table != null && table.TryGetSlotDefault(slot, out int defId))
                return defId;
            return slot == PrimarySlot ? WeaponCatalogPort.DefaultRifleId : -1;
        }

        /// <summary>
        /// 开局首次 Spawn 时一次性灌入实体局内初始配装（重连严禁再次调用，局内选枪变更永不回写局外）。
        /// 传入负数（如 -1 表示未携带）将静默使用表默认；传入非负非法 id 则回落默认并置 <paramref name="hadInvalid"/> 为 true。
        /// </summary>
        public static void SeedEntityLoadout(WorldState s, int entitySlot, WeaponCatalog table,
            int primaryWeaponId, int secondaryWeaponId, out bool hadInvalid)
        {
            hadInvalid = false;
            if (s == null || table == null || entitySlot < 0 || entitySlot >= s.Loadouts.Length)
                return;

            int resolvedPrimary = ResolveOrDefault(table, PrimarySlot, primaryWeaponId, out bool badPrimary);
            int resolvedSecondary = ResolveOrDefault(table, SecondarySlot, secondaryWeaponId, out bool badSecondary);
            hadInvalid = badPrimary || badSecondary;

            if (resolvedPrimary >= 0)
                s.Loadouts[entitySlot].SetWeaponId(PrimarySlot, resolvedPrimary);
            if (resolvedSecondary >= 0)
                s.Loadouts[entitySlot].SetWeaponId(SecondarySlot, resolvedSecondary);
        }
    }
}
