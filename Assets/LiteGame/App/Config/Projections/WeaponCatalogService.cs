using System;
using System.Collections.Generic;
using System.Threading;
using Cysharp.Threading.Tasks;
using LiteFramework.Services.Content.Loading;
using LiteGame.App.Config;
using LiteGame.App.Contracts.Loadout;
using LiteGame.Battle.Combat.Weapons.Presentation;
using UnityEngine;

namespace LiteGame.App.Config.Projections
{
    /// <summary>
    /// 基于 <see cref="IConfigService"/> 与 <see cref="IContentService"/> 的武器展示目录实现：
    /// 单源读取 <c>WeaponPresentationCatalog</c>（源自 tb_weapon 与 tb_weapon_category），并按需加载武器 ViewPrefab。
    /// </summary>
    internal sealed class WeaponCatalogService : IWeaponCatalogService
    {
        private readonly IConfigService _config;
        private readonly IContentService _content;

        public WeaponCatalogService(IConfigService config, IContentService content)
        {
            _config = config ?? throw new ArgumentNullException(nameof(config));
            _content = content;
        }

        public IReadOnlyList<WeaponCategoryInfo> Categories
        {
            get
            {
                WeaponPresentationCatalog cat = ActiveCatalog;
                var list = new List<WeaponCategoryInfo>(cat.Categories.Count);
                for (int i = 0; i < cat.Categories.Count; i++)
                {
                    WeaponCategorySpec c = cat.Categories[i];
                    list.Add(new WeaponCategoryInfo(c.Id, c.Slot, c.Archetype, c.NameKey, c.Order));
                }
                return list;
            }
        }

        public IReadOnlyList<WeaponDisplayInfo> Weapons
        {
            get
            {
                WeaponPresentationCatalog cat = ActiveCatalog;
                var list = new List<WeaponDisplayInfo>(cat.Specs.Count);
                for (int i = 0; i < cat.Specs.Count; i++)
                    list.Add(ToDisplay(cat.Specs[i]));
                return list;
            }
        }

        public bool TryGetWeapon(int weaponDefId, out WeaponDisplayInfo info)
        {
            if (ActiveCatalog.TryGet(weaponDefId, out WeaponVisualSpec spec))
            {
                info = ToDisplay(spec);
                return true;
            }
            info = default;
            return false;
        }

        public int GetSlotDefaultId(int slot)
        {
            if (_config.Weapons != null && _config.Weapons.TryGetSlotDefault(slot, out int id))
                return id;
            IReadOnlyList<WeaponVisualSpec> specs = ActiveCatalog.Specs;
            for (int i = 0; i < specs.Count; i++)
                if (specs[i].Slot == slot) return specs[i].WeaponDefId;
            return -1;
        }

        public IReadOnlyList<WeaponCategoryInfo> GetCategoriesForSlot(int slot)
        {
            WeaponPresentationCatalog cat = ActiveCatalog;
            var list = new List<WeaponCategoryInfo>();
            for (int i = 0; i < cat.Categories.Count; i++)
            {
                WeaponCategorySpec c = cat.Categories[i];
                if (c.Slot == slot)
                    list.Add(new WeaponCategoryInfo(c.Id, c.Slot, c.Archetype, c.NameKey, c.Order));
            }
            return list;
        }

        public IReadOnlyList<WeaponDisplayInfo> GetWeaponsFor(int slot, string archetype)
        {
            WeaponPresentationCatalog cat = ActiveCatalog;
            var list = new List<WeaponDisplayInfo>();
            for (int i = 0; i < cat.Specs.Count; i++)
            {
                WeaponVisualSpec spec = cat.Specs[i];
                if (spec.Slot != slot) continue;
                if (!string.IsNullOrEmpty(archetype) &&
                    !string.Equals(spec.Archetype, archetype, StringComparison.OrdinalIgnoreCase))
                    continue;
                list.Add(ToDisplay(spec));
            }
            return list;
        }

        public async UniTask<IWeaponPrefabLease> LoadWeaponPrefabAsync(int weaponDefId, CancellationToken ct = default)
        {
            if (_content == null) return null;
            if (!ActiveCatalog.TryGet(weaponDefId, out WeaponVisualSpec spec)) return null;
            if (string.IsNullOrWhiteSpace(spec.ViewPrefabLocation)) return null;

            AssetLease<GameObject> lease = await _content.AcquireAsync<GameObject>(spec.ViewPrefabLocation, ct: ct);
            if (lease == null || lease.Asset == null)
            {
                lease?.Dispose();
                return null;
            }
            return new AssetHandleLease(lease);
        }

        public async UniTask<IWeaponSpriteLease> LoadWeaponIconAsync(int weaponDefId, CancellationToken ct = default)
        {
            if (_content == null) return null;
            if (!ActiveCatalog.TryGet(weaponDefId, out WeaponVisualSpec spec)) return null;
            string iconName = spec.IconName;
            if (string.IsNullOrWhiteSpace(iconName)) return null;

            string primaryPath = iconName.Contains("/") ? iconName : $"{LiteGame.App.Contracts.AssetKeys.UI.WeaponIconDir}/{iconName}.png";
            AssetLease<Sprite> lease = await TryAcquireSpriteAsync(primaryPath, ct);
            return lease != null ? new SpriteHandleLease(lease) : null;
        }

        private async UniTask<AssetLease<Sprite>> TryAcquireSpriteAsync(string location, CancellationToken ct)
        {
            try
            {
                AssetLease<Sprite> lease = await _content.AcquireAsync<Sprite>(location, ct: ct);
                if (lease != null && lease.Asset != null) return lease;
                lease?.Dispose();
                return null;
            }
            catch (OperationCanceledException)
            {
                throw;
            }
            catch
            {
                return null;
            }
        }

        private WeaponPresentationCatalog ActiveCatalog
            => _config.WeaponPresentation ?? WeaponPresentationCatalog.Default;

        private static WeaponDisplayInfo ToDisplay(WeaponVisualSpec s)
            => new WeaponDisplayInfo(s.WeaponDefId, s.DisplayName, s.Archetype, s.Slot,
                s.Damage, s.Rpm, s.MagazineSize, s.Range, s.ViewPrefabLocation, s.IconName);

        private sealed class AssetHandleLease : IWeaponPrefabLease
        {
            private AssetLease<GameObject> _handle;
            public AssetHandleLease(AssetLease<GameObject> handle) => _handle = handle;
            public object PrefabObject => _handle?.Asset;
            public void Dispose()
            {
                _handle?.Dispose();
                _handle = null;
            }
        }

        private sealed class SpriteHandleLease : IWeaponSpriteLease
        {
            private AssetLease<Sprite> _handle;
            public SpriteHandleLease(AssetLease<Sprite> handle) => _handle = handle;
            public object SpriteObject => _handle?.Asset;
            public void Dispose()
            {
                _handle?.Dispose();
                _handle = null;
            }
        }
    }
}
