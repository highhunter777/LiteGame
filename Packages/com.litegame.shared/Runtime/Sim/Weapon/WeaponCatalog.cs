using LiteSim.Pipeline;
namespace LiteSim.Weapon
{
    /// <summary>
    /// 武器表实例（tb_weapon 装载产物；技术债 #1 家族——与 <see cref="CombatConfig"/> 同规： 装载链产出实例、经参数显式传入机制消费，**无静态可变存储**）。
    /// </summary>
    public sealed class WeaponCatalog
    {
        /// <summary>行容量。</summary>
        public const int MaxRows = 16;

        private readonly WeaponDef[] _defs = new WeaponDef[MaxRows];
        private readonly bool[] _has = new bool[MaxRows];
        private readonly int[] _slotDefaults = new int[SimConstants.WeaponSlotsPerEntity];
        private readonly bool[] _slotHasDefault = new bool[SimConstants.WeaponSlotsPerEntity];
        private int _count;

        /// <summary>已装载行数（诊断/断言用）。</summary>
        public int LoadedCount => _count;

        /// <summary>行回填（装载期唯一写入窗；重复 id 覆盖）。id 越界忽略并返回 false。</summary>
        public bool SetRow(int id, int damage, int rpm, int magazineSize, int reserveAmmo, int maxReserveAmmo,
            int reloadFrames, float range, float spread, int pellets, int switchFrames, bool automatic,
            bool boltAction = false, bool isMelee = false, int slot = 0,
            float falloffStart = 0f, float falloffEnd = 0f, float minDamageRatio = 1f,
            float moveSpeedScale = 1f, float aimMoveSpeedScale = 1f, int fireStanceFrames = 0,
            float headMult = 2f, float limbMult = 1f,
            float hipSpread = 0f, float firstShotSpread = 0f, float hipMinSpread = 0f,
            float moveSpreadWeight = 0f, int bloomPerShot = 0, int bloomDecayPerFrame = 0,
            int pelletCenterCount = 0, float pelletCenterSpreadRatio = 0.35f, bool shellReload = false, int adsFrames = 0)
        {
            if (id < 0 || id >= MaxRows) return false;
            _defs[id] = new WeaponDef(id, damage, rpm, magazineSize, reserveAmmo, maxReserveAmmo, reloadFrames,
                range, spread, pellets, switchFrames, automatic, boltAction, isMelee, slot,
                falloffStart, falloffEnd, minDamageRatio, moveSpeedScale, aimMoveSpeedScale, fireStanceFrames,
                headMult, limbMult, hipSpread, firstShotSpread, hipMinSpread, moveSpreadWeight,
                bloomPerShot, bloomDecayPerFrame, pelletCenterCount, pelletCenterSpreadRatio, shellReload, adsFrames);
            _has[id] = true;
            _count++;
            return true;
        }

        /// <summary>槽位默认武器注册（tb_weapon <c>slot</c> 列 → 武器 id；装载期与 <see cref="SetRow"/> 同窗）。
        /// **first-wins**：同槽多行取装载序首行（表字节固定 ⇒ 装载序确定）。槽位越界/目标行未在册 → 拒绝（false）。</summary>
        public bool SetSlotDefault(int slot, int weaponId)
        {
            if (slot < 0 || slot >= SimConstants.WeaponSlotsPerEntity) return false;
            if (weaponId < 0 || weaponId >= MaxRows || !_has[weaponId]) return false;
            if (_slotHasDefault[slot]) return false;
            _slotDefaults[slot] = weaponId;
            _slotHasDefault[slot] = true;
            return true;
        }

        /// <summary>查槽位默认武器 id（切枪装备/懒装备的"槽位 → 定义"单源；未注册槽 → false）。</summary>
        public bool TryGetSlotDefault(int slot, out int weaponId)
        {
            if (slot >= 0 && slot < SimConstants.WeaponSlotsPerEntity && _slotHasDefault[slot])
            {
                weaponId = _slotDefaults[slot];
                return true;
            }
            weaponId = -1;
            return false;
        }

        /// <summary>查武器定义（未装载的 id → false）。</summary>
        public bool TryGet(int id, out WeaponDef def)
        {
            if (id >= 0 && id < MaxRows && _has[id])
            {
                def = _defs[id];
                return true;
            }
            def = default;
            return false;
        }

        /// <summary>内置默认表（仅默认步枪一行；未装载兜底——**属性返回新实例**，防共享可变存储）。
        /// 槽位默认映射同步注册（槽 0 → 步枪），与装载链同构。</summary>
        public static WeaponCatalog Default
        {
            get
            {
                var table = new WeaponCatalog();
                WeaponDef d = WeaponCatalogPort.DefaultRifle;
                table.SetRow(d.Id, d.Damage, d.Rpm, d.MagazineSize, d.ReserveAmmo, d.MaxReserveAmmo, d.ReloadFrames,
                    d.Range, d.Spread, d.Pellets, d.SwitchFrames, d.Automatic, d.BoltAction, d.IsMelee, d.Slot,
                    d.FalloffStart, d.FalloffEnd, d.MinDamageRatio, d.MoveSpeedScale, d.AimMoveSpeedScale,
                    d.FireStanceFrames, d.HeadMult, d.LimbMult, d.HipSpread, d.FirstShotSpread, d.HipMinSpread,
                    d.MoveSpreadWeight, d.BloomPerShot, d.BloomDecayPerFrame,
                    d.PelletCenterCount, d.PelletCenterSpreadRatio, d.ShellReload, d.AdsFrames);
                table.SetSlotDefault(0, d.Id);
                return table;
            }
        }
    }
}
