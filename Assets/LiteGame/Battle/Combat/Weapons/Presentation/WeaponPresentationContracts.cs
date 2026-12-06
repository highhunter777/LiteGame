using System;
using System.Collections.Generic;
using LiteGame.Battle.Combat.Characters.Presentation.Drivers.Ik;
using UnityEngine;

namespace LiteGame.Battle.Combat.Weapons.Presentation
{
    /// <summary>单把武器的客户端表现规格（由 `#weapon` 表现列投影，不进入 Sim 确定性层）。</summary>
    public readonly struct WeaponVisualSpec
    {
        public readonly int WeaponDefId;
        public readonly string Archetype;
        public readonly string ViewPrefabLocation;
        public readonly string VfxName;
        public readonly string FireSfxLocation;
        public readonly string EquipSfxLocation;
        public readonly string IconName;
        public readonly ReloadFreeHand ReloadFreeHand;
        public readonly bool LaserSight;
        public readonly float RecoilBack;
        public readonly float RecoilPitchDeg;
        public readonly float PartTravel;
        public readonly int ScopeMaxZoom;
        public readonly bool BoltAction;
        public readonly string DisplayName;
        public readonly int Slot;
        public readonly int Damage;
        public readonly int Rpm;
        public readonly int MagazineSize;
        public readonly float Range;
        public readonly float RecoilPitchPerShot;
        public readonly float RecoilYawJitter;
        public readonly float RecoilRecoverRate;
        public readonly int AdsFrames;

        public WeaponVisualSpec(int weaponDefId, string archetype, string viewPrefabLocation, string vfxName,
            string fireSfxLocation, string equipSfxLocation, string iconName, ReloadFreeHand reloadFreeHand,
            bool laserSight, float recoilBack, float recoilPitchDeg, float partTravel,
            int scopeMaxZoom = 0, bool boltAction = false,
            string displayName = "", int slot = 0, int damage = 0, int rpm = 0, int magazineSize = 0, float range = 0f,
            float recoilPitchPerShot = 0f, float recoilYawJitter = 0f, float recoilRecoverRate = 0f, int adsFrames = 0)
        {
            WeaponDefId = weaponDefId;
            Archetype = archetype ?? string.Empty;
            ViewPrefabLocation = viewPrefabLocation ?? string.Empty;
            VfxName = vfxName ?? string.Empty;
            FireSfxLocation = fireSfxLocation ?? string.Empty;
            EquipSfxLocation = equipSfxLocation ?? string.Empty;
            IconName = iconName ?? string.Empty;
            ReloadFreeHand = reloadFreeHand;
            LaserSight = laserSight;
            RecoilBack = recoilBack;
            RecoilPitchDeg = recoilPitchDeg;
            PartTravel = partTravel;
            ScopeMaxZoom = scopeMaxZoom;
            BoltAction = boltAction;
            DisplayName = displayName ?? string.Empty;
            Slot = slot;
            Damage = damage;
            Rpm = rpm;
            MagazineSize = magazineSize;
            Range = range;
            RecoilPitchPerShot = recoilPitchPerShot;
            RecoilYawJitter = recoilYawJitter;
            RecoilRecoverRate = recoilRecoverRate;
            AdsFrames = adsFrames;
        }
    }

    /// <summary>武器展示分类规格（由 `tb_weapon_category` 投影，背包页与局内 B 面板共用单源）。</summary>
    public readonly struct WeaponCategorySpec
    {
        public readonly int Id;
        public readonly int Slot;
        public readonly string Archetype;
        public readonly string NameKey;
        public readonly int Order;

        public WeaponCategorySpec(int id, int slot, string archetype, string nameKey, int order)
        {
            Id = id;
            Slot = slot;
            Archetype = archetype ?? string.Empty;
            NameKey = nameKey ?? string.Empty;
            Order = order;
        }
    }

    /// <summary>对局武器表现目录（`tbweapon` 表现列投影；缺表/测试装配回落 <see cref="Default"/>）。</summary>
    public sealed class WeaponPresentationCatalog
    {
        public const string WeaponsContentDir = LiteGame.App.Contracts.AssetKeys.Battle.WeaponsContentDir;
        public const string FireSfxDir = LiteGame.App.Contracts.AssetKeys.Audio.FireSfxDir;
        public const string EquipSfxDir = LiteGame.App.Contracts.AssetKeys.Audio.EquipSfxDir;

        private readonly Dictionary<int, WeaponVisualSpec> _byId;
        private readonly WeaponVisualSpec[] _specs;
        private readonly WeaponCategorySpec[] _categories;

        public WeaponPresentationCatalog(IReadOnlyList<WeaponVisualSpec> specs,
            IReadOnlyList<WeaponCategorySpec> categories = null)
        {
            if (specs == null) throw new ArgumentNullException(nameof(specs));
            _byId = new Dictionary<int, WeaponVisualSpec>(specs.Count);
            var list = new List<WeaponVisualSpec>(specs.Count);
            for (int i = 0; i < specs.Count; i++)
            {
                WeaponVisualSpec spec = specs[i];
                _byId[spec.WeaponDefId] = spec;
                list.Add(spec);
            }
            _specs = list.ToArray();
            if (categories != null && categories.Count > 0)
            {
                var cats = new List<WeaponCategorySpec>(categories);
                cats.Sort((a, b) => a.Slot != b.Slot ? a.Slot.CompareTo(b.Slot) : a.Order.CompareTo(b.Order));
                _categories = cats.ToArray();
            }
            else
            {
                _categories = DefaultCategories;
            }
        }

        public IReadOnlyList<WeaponVisualSpec> Specs => _specs;
        public IReadOnlyList<WeaponCategorySpec> Categories => _categories;

        private static readonly WeaponCategorySpec[] DefaultCategories =
        {
            new WeaponCategorySpec(1, 0, "rifle", "UI.WeaponCategory.Rifle", 1),
            new WeaponCategorySpec(2, 0, "shotgun", "UI.WeaponCategory.Shotgun", 2),
            new WeaponCategorySpec(3, 0, "sniper", "UI.WeaponCategory.Sniper", 3),
            new WeaponCategorySpec(4, 0, "smg", "UI.WeaponCategory.Smg", 4),
            new WeaponCategorySpec(5, 0, "lmg", "UI.WeaponCategory.Lmg", 5),
            new WeaponCategorySpec(6, 1, "pistol", "UI.WeaponCategory.Pistol", 1),
            new WeaponCategorySpec(7, 2, "melee", "UI.WeaponCategory.Melee", 1),
        };

        public bool TryGet(int weaponDefId, out WeaponVisualSpec spec) => _byId.TryGetValue(weaponDefId, out spec);

        public static string BuildPrefabLocation(string viewPrefab)
            => string.IsNullOrWhiteSpace(viewPrefab) ? string.Empty
                : viewPrefab.Contains("/") ? viewPrefab : $"{WeaponsContentDir}/{viewPrefab}.prefab";

        public static string BuildFireSfxLocation(string sfx)
            => string.IsNullOrWhiteSpace(sfx) ? string.Empty
                : sfx.Contains("/") ? sfx : $"{FireSfxDir}/{sfx}.wav";

        public static string BuildEquipSfxLocation(string equipSfx)
            => string.IsNullOrWhiteSpace(equipSfx) ? string.Empty
                : equipSfx.Contains("/") ? equipSfx : $"{EquipSfxDir}/{equipSfx}.wav";

        public static ReloadFreeHand ParseReloadFreeHand(string raw)
        {
            if (string.Equals(raw, "left", StringComparison.OrdinalIgnoreCase)) return ReloadFreeHand.Left;
            if (string.Equals(raw, "both", StringComparison.OrdinalIgnoreCase)) return ReloadFreeHand.Both;
            return ReloadFreeHand.Right;
        }

        /// <summary>内置默认表现目录（与 `weapon.xlsx` 步枪/霰弹行一致，供单测与降级装配使用）。</summary>
        public static WeaponPresentationCatalog Default { get; } = new WeaponPresentationCatalog(new[]
        {
            new WeaponVisualSpec(
                weaponDefId: 0,
                archetype: "rifle",
                viewPrefabLocation: BuildPrefabLocation("Weapon_M4"),
                vfxName: "fx_muzzle_flash",
                fireSfxLocation: BuildFireSfxLocation("sfx_gun_fire_rifle_01"),
                equipSfxLocation: BuildEquipSfxLocation("sfx_gun_rifle_equip"),
                iconName: "ICON_M4_8",
                reloadFreeHand: ReloadFreeHand.Right,
                laserSight: true,
                recoilBack: 0.035f,
                recoilPitchDeg: 2.8f,
                partTravel: 0.045f,
                displayName: "M4A1",
                recoilPitchPerShot: 0.55f,
                recoilYawJitter: 0.22f,
                recoilRecoverRate: 9f,
                adsFrames: 15),
            new WeaponVisualSpec(
                weaponDefId: 1,
                archetype: "shotgun",
                viewPrefabLocation: BuildPrefabLocation("Weapon_Shotgun"),
                vfxName: "fx_muzzle_flash",
                fireSfxLocation: BuildFireSfxLocation("sfx_gun_fire_shotgun_01"),
                equipSfxLocation: BuildEquipSfxLocation("sfx_gun_shotgun_equip"),
                iconName: "ICON_Bennelli_M4",
                reloadFreeHand: ReloadFreeHand.Right,
                laserSight: false,
                recoilBack: 0.075f,
                recoilPitchDeg: 7.5f,
                partTravel: 0.09f,
                displayName: "BENELLI M4",
                slot: 0,
                recoilPitchPerShot: 2.2f,
                recoilYawJitter: 0.6f,
                recoilRecoverRate: 7f,
                adsFrames: 14),
        });
    }

    /// <summary>
    /// 武器瞄准激光的支持策略（客户端表现开关——由 <see cref="WeaponPresentationCatalog"/> 驱动）。
    /// </summary>
    public static class LaserSightPolicy
    {
        /// <summary>该武器是否支持瞄准激光（使用默认目录；可选表现覆写返回非空时按覆写值）。</summary>
        public static bool Supports(int weaponDefId, Func<bool?> laserSightOverride = null)
            => Supports(weaponDefId, WeaponPresentationCatalog.Default, laserSightOverride);

        /// <summary>按已装载的武器表现目录判定该武器是否开启瞄准激光。</summary>
        public static bool Supports(int weaponDefId, WeaponPresentationCatalog catalog,
            Func<bool?> laserSightOverride = null)
        {
            if (laserSightOverride != null && laserSightOverride() is bool overridden) return overridden;
            WeaponPresentationCatalog active = catalog ?? WeaponPresentationCatalog.Default;
            return active.TryGet(weaponDefId, out WeaponVisualSpec spec) && spec.LaserSight;
        }
    }

    /// <summary>
    /// 武器挂载点解析（激光/枪口火光等"装在武器上"的表现件共用——优先解析当前激活武器下的 <c>Muzzle</c>）。
    /// </summary>
    public static class WeaponMounts
    {
        public const string WeaponSocketName = "Socket_Weapon";

        /// <summary>胸腔下的角色空间持枪枢轴（肩托模式下武器的父节点）。</summary>
        public const string WeaponPivotName = "WeaponPivot";

        /// <summary>持枪枢轴下的肩窝点：武器 <see cref="StockButtName"/> 在肩托模式下对齐到此处。</summary>
        public const string ShoulderPocketName = "Shoulder_Pocket";

        /// <summary>武器 Prefab 内的枪托底板锚点。</summary>
        public const string StockButtName = "Stock_Butt";

        /// <summary>在角色视图层级里查找胸腔持枪枢轴 <c>WeaponPivot</c>。</summary>
        public static Transform FindWeaponPivot(Transform viewRoot)
            => viewRoot == null ? null : FindDescendant(viewRoot, WeaponPivotName);

        /// <summary>
        /// 肩托模式下武器根在 <paramref name="pivot"/> 局部空间的位置：使武器 <c>Stock_Butt</c> 落到 <c>Shoulder_Pocket</c>。
        /// 缺任一锚点时按零偏移处理。
        /// </summary>
        public static Vector3 ShoulderedLocalPosition(Transform pivot, Transform weaponRoot)
        {
            if (pivot == null || weaponRoot == null) return Vector3.zero;
            Transform pocket = pivot.Find(ShoulderPocketName);
            Transform butt = FindDescendant(weaponRoot, StockButtName);
            Vector3 pocketLocal = pocket != null ? pocket.localPosition : Vector3.zero;
            Vector3 buttInRoot = butt != null ? weaponRoot.InverseTransformPoint(butt.position) : Vector3.zero;
            return pocketLocal - buttInRoot;
        }

        /// <summary>在视图层级里查找当前激活的 <c>Muzzle</c> 挂点（跳过未激活的隐藏武器实例）。</summary>
        public static Transform FindMuzzle(Transform viewRoot)
            => viewRoot == null ? null : FindActiveDescendant(viewRoot, "Muzzle");

        /// <summary>在角色视图层级里查找右手武器挂点 <c>Socket_Weapon</c>。</summary>
        public static Transform FindWeaponSocket(Transform viewRoot)
            => viewRoot == null ? null : FindDescendant(viewRoot, WeaponSocketName);

        private static Transform FindActiveDescendant(Transform root, string name)
        {
            for (int i = 0; i < root.childCount; i++)
            {
                Transform child = root.GetChild(i);
                if (!child.gameObject.activeSelf) continue;
                if (child.name == name) return child;
                Transform found = FindActiveDescendant(child, name);
                if (found != null) return found;
            }
            return null;
        }

        private static Transform FindDescendant(Transform root, string name)
        {
            for (int i = 0; i < root.childCount; i++)
            {
                Transform child = root.GetChild(i);
                if (child.name == name) return child;
                Transform found = FindDescendant(child, name);
                if (found != null) return found;
            }
            return null;
        }
    }
}
