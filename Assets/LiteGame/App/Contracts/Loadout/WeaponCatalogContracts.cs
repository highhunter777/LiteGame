using System;
using System.Collections.Generic;
using System.Threading;
using Cysharp.Threading.Tasks;

namespace LiteGame.App.Contracts.Loadout
{
    /// <summary>单把武器的展示投影（由 tb_weapon 投影，供背包页与大厅预览只读消费）。</summary>
    public readonly struct WeaponDisplayInfo
    {
        public readonly int Id;
        public readonly string Name;
        public readonly string Archetype;
        public readonly int Slot;
        public readonly int Damage;
        public readonly int Rpm;
        public readonly int MagazineSize;
        public readonly float Range;
        public readonly string ViewPrefabLocation;
        public readonly string IconName;

        public WeaponDisplayInfo(int id, string name, string archetype, int slot, int damage, int rpm,
            int magazineSize, float range, string viewPrefabLocation, string iconName)
        {
            Id = id;
            Name = name ?? string.Empty;
            Archetype = archetype ?? string.Empty;
            Slot = slot;
            Damage = damage;
            Rpm = rpm;
            MagazineSize = magazineSize;
            Range = range;
            ViewPrefabLocation = viewPrefabLocation ?? string.Empty;
            IconName = iconName ?? string.Empty;
        }
    }

    /// <summary>武器展示分类投影（由 tb_weapon_category 投影）。</summary>
    public readonly struct WeaponCategoryInfo
    {
        public readonly int Id;
        public readonly int Slot;
        public readonly string Archetype;
        public readonly string NameKey;
        public readonly int Order;

        public WeaponCategoryInfo(int id, int slot, string archetype, string nameKey, int order)
        {
            Id = id;
            Slot = slot;
            Archetype = archetype ?? string.Empty;
            NameKey = nameKey ?? string.Empty;
            Order = order;
        }
    }

    /// <summary>已加载武器视图 Prefab 的所有权租约（释放即归还底层内容句柄；Contracts 保持无引擎依赖）。</summary>
    public interface IWeaponPrefabLease : IDisposable
    {
        object PrefabObject { get; }
    }

    /// <summary>已加载武器图标 Sprite 的所有权租约（释放即归还底层内容句柄；Contracts 保持无引擎依赖）。</summary>
    public interface IWeaponSpriteLease : IDisposable
    {
        object SpriteObject { get; }
    }

    /// <summary>
    /// 武器展示目录与模型加载端口（Business 层只读消费，由 App 层基于 Config + Content 实现，避免反向依赖 Battle）。
    /// </summary>
    public interface IWeaponCatalogService
    {
        IReadOnlyList<WeaponCategoryInfo> Categories { get; }
        IReadOnlyList<WeaponDisplayInfo> Weapons { get; }

        bool TryGetWeapon(int weaponDefId, out WeaponDisplayInfo info);
        int GetSlotDefaultId(int slot);
        IReadOnlyList<WeaponCategoryInfo> GetCategoriesForSlot(int slot);
        IReadOnlyList<WeaponDisplayInfo> GetWeaponsFor(int slot, string archetype);
        UniTask<IWeaponPrefabLease> LoadWeaponPrefabAsync(int weaponDefId, CancellationToken ct = default);
        UniTask<IWeaponSpriteLease> LoadWeaponIconAsync(int weaponDefId, CancellationToken ct = default);
    }
}
