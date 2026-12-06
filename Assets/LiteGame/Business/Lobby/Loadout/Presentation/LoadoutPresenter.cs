using System;
using System.Collections.Generic;
using Cysharp.Threading.Tasks;
using LiteFramework.Adapters.Unity;
using LiteGame.App.Contracts;
using LiteGame.App.Contracts.Loadout;
using LiteGame.Business.Account.Login.Logic.Contracts;
using LiteGame.Business.Lobby.Loadout.Logic.Contracts;
using LiteGame.HotFramework.UI.Mvp;
using LiteGame.HotFramework.UI.Runtime;
using LiteSim.Weapon;

namespace LiteGame.Business.Lobby.Loadout.Presentation
{
    public readonly struct LoadoutCategoryViewItem
    {
        public readonly int Slot;
        public readonly string Archetype;
        public readonly string Label;
        public readonly bool Selected;

        public LoadoutCategoryViewItem(int slot, string archetype, string label, bool selected)
        {
            Slot = slot;
            Archetype = archetype;
            Label = label;
            Selected = selected;
        }
    }

    public readonly struct LoadoutWeaponCardViewItem
    {
        public readonly int WeaponDefId;
        public readonly bool Selected;
        public readonly bool Equipped;

        public LoadoutWeaponCardViewItem(int weaponDefId, bool selected, bool equipped)
        {
            WeaponDefId = weaponDefId;
            Selected = selected;
            Equipped = equipped;
        }
    }

    public readonly struct LoadoutDetailViewState
    {
        public readonly string Name;
        public readonly string StatsText;
        public readonly bool EquipInteractable;
        public readonly string EquipButtonLabel;

        public LoadoutDetailViewState(string name, string statsText, bool equipInteractable, string equipButtonLabel)
        {
            Name = name;
            StatsText = statsText;
            EquipInteractable = equipInteractable;
            EquipButtonLabel = equipButtonLabel;
        }
    }

    /// <summary>配枪页左侧总览与状态栏只读快照（合并 5 个散落写口，防局部漏刷）。</summary>
    public readonly struct LoadoutSummaryState
    {
        public readonly string StatusBanner;
        public readonly int ViewingPresetIndex;
        public readonly int ActivePresetIndex;
        public readonly bool SetActiveInteractable;
        public readonly string SetActiveLabel;
        public readonly string PrimaryLabel;
        public readonly string SecondaryLabel;
        public readonly string MeleeLabel;
        public readonly string ThrowableLabel;
        public readonly int SelectedSlot;

        public LoadoutSummaryState(string statusBanner, int viewingPresetIndex, int activePresetIndex,
            bool setActiveInteractable, string setActiveLabel,
            string primaryLabel, string secondaryLabel, string meleeLabel, string throwableLabel,
            int selectedSlot)
        {
            StatusBanner = statusBanner;
            ViewingPresetIndex = viewingPresetIndex;
            ActivePresetIndex = activePresetIndex;
            SetActiveInteractable = setActiveInteractable;
            SetActiveLabel = setActiveLabel;
            PrimaryLabel = primaryLabel;
            SecondaryLabel = secondaryLabel;
            MeleeLabel = meleeLabel;
            ThrowableLabel = throwableLabel;
            SelectedSlot = selectedSlot;
        }
    }

    public interface ILoadoutPageView : IUIPageView, ILobbyTopBarView
    {
        event Action<int> PresetSelected;
        event Action<int> SlotSelected;
        event Action<int, string> CategorySelected;
        event Action<int> WeaponSelected;
        event Action SetActiveClicked;
        event Action EquipClicked;

        void RenderSummary(in LoadoutSummaryState state);
        void RenderCategoryTabs(IReadOnlyList<LoadoutCategoryViewItem> items);
        void RenderWeaponCards(IReadOnlyList<LoadoutWeaponCardViewItem> items, IWeaponCatalogService catalog,
            System.Threading.CancellationToken displayToken);
        void RenderDetail(in LoadoutDetailViewState state);
        void ShowStageWeapon(int weaponDefId, IWeaponCatalogService catalog, System.Threading.CancellationToken displayToken);
    }

    /// <summary>背包（配枪方案）页纯 C# Presenter：挂载公共顶栏子 Presenter，订阅 LoadoutChangedEvent 并以状态快照驱动 View。</summary>
    public sealed class LoadoutPresenter : PagePresenterBase<ILoadoutPageView>
    {
        private readonly ILoadoutService _loadout;
        private readonly IWeaponCatalogService _catalog;

        private int _viewingPresetIndex;
        private int _selectedSlot = LoadoutRules.PrimarySlot;
        private string _selectedArchetype;
        private int _selectedWeaponId = -1;
        private string _statusBannerOverride;
        private bool _closed = true;

        public LoadoutPresenter(ILoadoutService loadout, IWeaponCatalogService catalog)
        {
            _loadout = loadout ?? throw new ArgumentNullException(nameof(loadout));
            _catalog = catalog ?? throw new ArgumentNullException(nameof(catalog));
        }

        protected override void OnInit(IUIData data)
        {
            AddSubPresenter(new LobbyTopBarSubPresenter(PageIds.Page_Loadout, View));
        }

        protected override void OnShow(IUIData data)
        {
            _closed = false;
            _viewingPresetIndex = _loadout.ActivePresetIndex;
            _selectedSlot = LoadoutRules.PrimarySlot;
            _selectedArchetype = null;
            _selectedWeaponId = -1;
            _statusBannerOverride = null;

            View.PresetSelected += OnPresetSelected;
            View.SlotSelected += OnSlotSelected;
            View.CategorySelected += OnCategorySelected;
            View.WeaponSelected += OnWeaponSelected;
            View.SetActiveClicked += OnSetActiveClicked;
            View.EquipClicked += OnEquipClicked;
            TrackUnbind(() =>
            {
                View.PresetSelected -= OnPresetSelected;
                View.SlotSelected -= OnSlotSelected;
                View.CategorySelected -= OnCategorySelected;
                View.WeaponSelected -= OnWeaponSelected;
                View.SetActiveClicked -= OnSetActiveClicked;
                View.EquipClicked -= OnEquipClicked;
            });
            OnDomainEvent<LoadoutChangedEvent>(OnLoadoutChanged);

            if (_loadout.IsConfigured)
                RefreshFromServerAsync().ForgetLogged("LoadoutPresenter.refresh");

            RefreshAllViews();
        }

        protected override void OnHide()
        {
            _closed = true;
        }

        protected override void OnLanguageChanged()
        {
            if (!_closed) RefreshAllViews();
        }

        private void OnPresetSelected(int presetIndex)
        {
            if (presetIndex < 0 || presetIndex >= LoadoutRules.PresetCount) return;
            _viewingPresetIndex = presetIndex;
            RefreshAllViews();
        }

        private void OnSlotSelected(int slot)
        {
            if (slot == LoadoutRules.ThrowableSlot) return;
            _selectedSlot = slot;
            _selectedArchetype = null;
            _selectedWeaponId = -1;
            PushSummary();
            RefreshRightPanel();
        }

        private void OnCategorySelected(int slot, string archetype)
        {
            _selectedSlot = slot;
            _selectedArchetype = archetype;
            _selectedWeaponId = -1;
            PushSummary();
            RefreshRightPanel();
        }

        private void OnWeaponSelected(int weaponDefId)
        {
            _selectedWeaponId = weaponDefId;
            RefreshWeaponCardsAndDetail();
        }

        private void OnSetActiveClicked()
        {
            if (!_loadout.IsConfigured)
            {
                ShowToast("配枪服务暂不可用");
                return;
            }
            SetActiveAsync(_viewingPresetIndex).ForgetLogged("LoadoutPresenter.setActive");
        }

        private void OnEquipClicked()
        {
            if (_selectedWeaponId < 0 || !LoadoutRules.IsConfigurableSlot(_selectedSlot)) return;
            if (!_loadout.IsConfigured)
            {
                ShowToast("配枪服务暂不可用");
                return;
            }
            EquipAsync(_viewingPresetIndex, _selectedSlot, _selectedWeaponId).ForgetLogged("LoadoutPresenter.equip");
        }

        private void OnLoadoutChanged(LoadoutChangedEvent _)
        {
            if (!_closed) RefreshAllViews();
        }

        private async UniTask RefreshFromServerAsync()
        {
            int gen = DisplayGeneration;
            MetaCall<bool> res = await _loadout.RefreshAsync(DisplayToken);
            if (_closed || !IsDisplayCurrent(gen)) return;
            _statusBannerOverride = res.Ok ? null : "配枪服务暂不可用（只读）";
            RefreshAllViews();
        }

        private async UniTask SetActiveAsync(int presetIndex)
        {
            int gen = DisplayGeneration;
            MetaCall<bool> res = await _loadout.SetActivePresetAsync(presetIndex, DisplayToken);
            if (_closed || !IsDisplayCurrent(gen)) return;
            if (!res.Ok) ShowToast("切换出战方案失败：" + res.Reason);
        }

        private async UniTask EquipAsync(int presetIndex, int slot, int weaponDefId)
        {
            int gen = DisplayGeneration;
            MetaCall<bool> res = await _loadout.EquipWeaponAsync(presetIndex, slot, weaponDefId, DisplayToken);
            if (_closed || !IsDisplayCurrent(gen)) return;
            if (!res.Ok) ShowToast("保存配枪失败：" + res.Reason);
        }

        private void RefreshAllViews()
        {
            PushSummary();
            LoadoutPreset preset = GetViewingPreset();
            View.ShowStageWeapon(preset.PrimaryWeaponId, _catalog, DisplayToken);
            RefreshRightPanel();
        }

        private void PushSummary()
        {
            bool configured = _loadout.IsConfigured;
            string banner = _statusBannerOverride ?? (configured ? "SYS // ARMORY · 已同步至服务端" : "配枪服务暂不可用（只读）");
            LoadoutPreset preset = GetViewingPreset();
            int activeIdx = _loadout.ActivePresetIndex;
            bool viewingIsActive = _viewingPresetIndex == activeIdx;
            int meleeId = _catalog.GetSlotDefaultId(LoadoutRules.MeleeSlot);

            var summary = new LoadoutSummaryState(
                statusBanner: banner,
                viewingPresetIndex: _viewingPresetIndex,
                activePresetIndex: activeIdx,
                setActiveInteractable: configured && !viewingIsActive,
                setActiveLabel: viewingIsActive ? "当前出战方案 ★" : $"设方案{_viewingPresetIndex + 1}为出战",
                primaryLabel: "主武器 · " + WeaponNameOf(preset.PrimaryWeaponId),
                secondaryLabel: "副武器 · " + WeaponNameOf(preset.SecondaryWeaponId),
                meleeLabel: "近战 · " + WeaponNameOf(meleeId) + "（固定）",
                throwableLabel: "投掷物 · 未开放",
                selectedSlot: _selectedSlot);
            View.RenderSummary(in summary);
        }

        private void RefreshRightPanel()
        {
            IReadOnlyList<WeaponCategoryInfo> cats = _catalog.Categories;
            if (cats.Count == 0)
            {
                View.RenderCategoryTabs(Array.Empty<LoadoutCategoryViewItem>());
                View.RenderWeaponCards(Array.Empty<LoadoutWeaponCardViewItem>(), _catalog, DisplayToken);
                RefreshDetail();
                return;
            }

            if (string.IsNullOrEmpty(_selectedArchetype) || !ContainsArchetype(cats, _selectedArchetype))
            {
                IReadOnlyList<WeaponCategoryInfo> slotCats = _catalog.GetCategoriesForSlot(_selectedSlot);
                _selectedArchetype = slotCats.Count > 0 ? slotCats[0].Archetype : cats[0].Archetype;
            }

            var catItems = new LoadoutCategoryViewItem[cats.Count];
            for (int i = 0; i < cats.Count; i++)
            {
                WeaponCategoryInfo cat = cats[i];
                bool selected = cat.Slot == _selectedSlot
                    && string.Equals(cat.Archetype, _selectedArchetype, StringComparison.OrdinalIgnoreCase);
                string label = !string.IsNullOrEmpty(cat.NameKey)
                    ? Translate(cat.NameKey)
                    : FallbackCategoryName(cat.Archetype);
                catItems[i] = new LoadoutCategoryViewItem(cat.Slot, cat.Archetype, label, selected);
            }
            View.RenderCategoryTabs(catItems);
            RefreshWeaponCardsAndDetail();
        }

        private void RefreshWeaponCardsAndDetail()
        {
            IReadOnlyList<WeaponDisplayInfo> weapons = _catalog.GetWeaponsFor(_selectedSlot, _selectedArchetype);
            int equippedId = GetEquippedWeaponIdForSelectedSlot();

            if (_selectedWeaponId < 0 || !ContainsWeapon(weapons, _selectedWeaponId))
                _selectedWeaponId = ContainsWeapon(weapons, equippedId)
                    ? equippedId
                    : (weapons.Count > 0 ? weapons[0].Id : -1);

            var cards = new LoadoutWeaponCardViewItem[weapons.Count];
            for (int i = 0; i < weapons.Count; i++)
            {
                int id = weapons[i].Id;
                cards[i] = new LoadoutWeaponCardViewItem(id, id == _selectedWeaponId, id == equippedId);
            }
            View.RenderWeaponCards(cards, _catalog, DisplayToken);
            RefreshDetail();
        }

        private void RefreshDetail()
        {
            if (_selectedWeaponId < 0 || !_catalog.TryGetWeapon(_selectedWeaponId, out WeaponDisplayInfo info))
            {
                View.RenderDetail(new LoadoutDetailViewState("未选择武器", string.Empty, false, "装备"));
                return;
            }

            string stats = $"单发伤害：{info.Damage}   |   射速：{info.Rpm} RPM\n弹匣容量：{info.MagazineSize}   |   有效射程：{info.Range:F0} m";
            bool configurable = LoadoutRules.IsConfigurableSlot(_selectedSlot);
            bool configured = _loadout.IsConfigured;
            int equippedId = GetEquippedWeaponIdForSelectedSlot();

            bool interactable;
            string btnLabel;
            if (!configurable)
            {
                interactable = false;
                btnLabel = "固定装备";
            }
            else if (equippedId == info.Id)
            {
                interactable = false;
                btnLabel = "已装备";
            }
            else
            {
                interactable = configured;
                string slotLabel = _selectedSlot == LoadoutRules.PrimarySlot ? "主武器" : "副武器";
                btnLabel = $"装备到{slotLabel}";
            }

            View.RenderDetail(new LoadoutDetailViewState(info.Name, stats, interactable, btnLabel));
        }

        private LoadoutPreset GetViewingPreset()
        {
            if (_loadout.Presets != null && _viewingPresetIndex >= 0 && _viewingPresetIndex < _loadout.Presets.Count)
                return _loadout.Presets[_viewingPresetIndex];
            return new LoadoutPreset(0,
                _catalog.GetSlotDefaultId(LoadoutRules.PrimarySlot),
                _catalog.GetSlotDefaultId(LoadoutRules.SecondarySlot));
        }

        private int GetEquippedWeaponIdForSelectedSlot()
        {
            LoadoutPreset p = GetViewingPreset();
            if (_selectedSlot == LoadoutRules.PrimarySlot) return p.PrimaryWeaponId;
            if (_selectedSlot == LoadoutRules.SecondarySlot) return p.SecondaryWeaponId;
            return _catalog.GetSlotDefaultId(LoadoutRules.MeleeSlot);
        }

        private string WeaponNameOf(int weaponId)
            => _catalog.TryGetWeapon(weaponId, out WeaponDisplayInfo info) ? info.Name : $"武器 #{weaponId}";

        private static bool ContainsArchetype(IReadOnlyList<WeaponCategoryInfo> cats, string archetype)
        {
            for (int i = 0; i < cats.Count; i++)
                if (string.Equals(cats[i].Archetype, archetype, StringComparison.OrdinalIgnoreCase))
                    return true;
            return false;
        }

        private static bool ContainsWeapon(IReadOnlyList<WeaponDisplayInfo> weapons, int weaponId)
        {
            for (int i = 0; i < weapons.Count; i++)
                if (weapons[i].Id == weaponId) return true;
            return false;
        }

        private static string FallbackCategoryName(string archetype)
        {
            switch (archetype?.ToLowerInvariant())
            {
                case "rifle": return "AR";
                case "shotgun": return "散弹";
                case "sniper": return "狙击";
                case "smg": return "冲锋";
                case "lmg": return "轻机枪";
                case "pistol": return "手枪";
                case "melee": return "匕首";
                default: return archetype ?? string.Empty;
            }
        }
    }
}
