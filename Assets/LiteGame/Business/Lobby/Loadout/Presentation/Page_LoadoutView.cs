using System;
using System.Collections.Generic;
using System.Threading;
using Cysharp.Threading.Tasks;
using LiteFramework.Adapters.Unity;
using LiteGame.App.Contracts;
using LiteGame.App.Contracts.Loadout;
using LiteGame.HotFramework.UI.Mvp;
using LiteSim.Weapon;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace LiteGame.Business.Lobby.Loadout.Presentation
{
    /// <summary>背包（配枪方案）页纯 View：控件绑定、动态节点渲染与 3D 武器舞台组件承载。</summary>
    public sealed class Page_LoadoutView : PageViewBase, ILoadoutPageView
    {
        private static readonly Color AccentCyan = new Color(0f, 0.698f, 1f, 1f);
        private static readonly Color SelectedCardBg = new Color(0.14f, 0.36f, 0.50f, 0.96f);
        private static readonly Color WhiteBlock = new Color(0.941f, 0.949f, 0.961f, 0.96f);
        private static readonly Color DarkBlock = new Color(0.118f, 0.141f, 0.180f, 0.92f);
        private static readonly Color DarkText = new Color(0.055f, 0.067f, 0.086f, 1f);
        private static readonly Color LightText = new Color(0.949f, 0.961f, 0.973f, 1f);

        [Header("顶部导航")]
        [SerializeField] private Button _lobbyTabButton;
        [SerializeField] private Button _recordsTabButton;
        [SerializeField] private Button _backButton;
        [SerializeField] private TMP_Text _statusBannerText;

        [Header("左侧：5 套方案页签与 3D 角色")]
        [SerializeField] private Button[] _presetTabButtons;
        [SerializeField] private TMP_Text[] _presetTabTexts;
        [SerializeField] private Animator _characterAnimator;
        [SerializeField] private Button _setActivePresetButton;
        [SerializeField] private TMP_Text _setActivePresetText;

        [Header("左侧：四槽配枪卡")]
        [SerializeField] private Button _primarySlotButton;
        [SerializeField] private TMP_Text _primarySlotValueText;
        [SerializeField] private Image _primarySlotHighlight;
        [SerializeField] private Button _secondarySlotButton;
        [SerializeField] private TMP_Text _secondarySlotValueText;
        [SerializeField] private Image _secondarySlotHighlight;
        [SerializeField] private Button _meleeSlotButton;
        [SerializeField] private TMP_Text _meleeSlotValueText;
        [SerializeField] private Image _meleeSlotHighlight;
        [SerializeField] private Button _throwableSlotButton;
        [SerializeField] private TMP_Text _throwableSlotValueText;

        [Header("右侧：分类页签、武器列表与详情")]
        [SerializeField] private RectTransform _categoryTabsContainer;
        [SerializeField] private Button _categoryTabTemplate;
        [SerializeField] private RectTransform _weaponListContainer;
        [SerializeField] private Button _weaponCardTemplate;
        [SerializeField] private TMP_Text _detailNameText;
        [SerializeField] private TMP_Text _detailStatsText;
        [SerializeField] private Button _equipButton;
        [SerializeField] private TMP_Text _equipButtonText;

        private readonly List<GameObject> _spawnedCategoryTabs = new List<GameObject>();
        private readonly List<GameObject> _spawnedWeaponCards = new List<GameObject>();
        private readonly List<IWeaponSpriteLease> _iconLeases = new List<IWeaponSpriteLease>();
        private LobbyCharacterStageComponent _characterStage;
        private int _iconBatchGeneration;
        private bool _unbound = true;

        public event Action<int> TopNavRequested;
        public event Action BackRequested;
        public event Action<int> PresetSelected;
        public event Action<int> SlotSelected;
        public event Action<int, string> CategorySelected;
        public event Action<int> WeaponSelected;
        public event Action SetActiveClicked;
        public event Action EquipClicked;

        public override void ValidateBindings(Action<string> reportMissing)
        {
            Required(_backButton, nameof(_backButton), reportMissing);
            Required(_setActivePresetButton, nameof(_setActivePresetButton), reportMissing);
            Required(_setActivePresetText, nameof(_setActivePresetText), reportMissing);
            Required(_primarySlotButton, nameof(_primarySlotButton), reportMissing);
            Required(_primarySlotValueText, nameof(_primarySlotValueText), reportMissing);
            Required(_secondarySlotButton, nameof(_secondarySlotButton), reportMissing);
            Required(_secondarySlotValueText, nameof(_secondarySlotValueText), reportMissing);
            Required(_meleeSlotButton, nameof(_meleeSlotButton), reportMissing);
            Required(_meleeSlotValueText, nameof(_meleeSlotValueText), reportMissing);
            Required(_throwableSlotButton, nameof(_throwableSlotButton), reportMissing);
            Required(_throwableSlotValueText, nameof(_throwableSlotValueText), reportMissing);
            Required(_categoryTabsContainer, nameof(_categoryTabsContainer), reportMissing);
            Required(_categoryTabTemplate, nameof(_categoryTabTemplate), reportMissing);
            Required(_weaponListContainer, nameof(_weaponListContainer), reportMissing);
            Required(_weaponCardTemplate, nameof(_weaponCardTemplate), reportMissing);
            Required(_detailNameText, nameof(_detailNameText), reportMissing);
            Required(_detailStatsText, nameof(_detailStatsText), reportMissing);
            Required(_equipButton, nameof(_equipButton), reportMissing);
            Required(_equipButtonText, nameof(_equipButtonText), reportMissing);
        }

        protected override void OnBindView()
        {
            _unbound = false;
            if (_categoryTabTemplate != null) _categoryTabTemplate.gameObject.SetActive(false);
            if (_weaponCardTemplate != null) _weaponCardTemplate.gameObject.SetActive(false);
            if (_throwableSlotButton != null) _throwableSlotButton.interactable = false;

            _characterStage?.Dispose();
            _characterStage = new LobbyCharacterStageComponent(_characterAnimator);

            if (_lobbyTabButton != null) Listen(_lobbyTabButton.onClick, () => TopNavRequested?.Invoke(PageIds.Page_Lobby));
            if (_recordsTabButton != null) Listen(_recordsTabButton.onClick, () => TopNavRequested?.Invoke(PageIds.Page_Records));
            Listen(_backButton.onClick, () => BackRequested?.Invoke());

            if (_presetTabButtons != null)
            {
                for (int i = 0; i < _presetTabButtons.Length; i++)
                {
                    int idx = i;
                    if (_presetTabButtons[i] != null)
                        Listen(_presetTabButtons[i].onClick, () => PresetSelected?.Invoke(idx));
                }
            }

            Listen(_primarySlotButton.onClick, () => SlotSelected?.Invoke(LoadoutRules.PrimarySlot));
            Listen(_secondarySlotButton.onClick, () => SlotSelected?.Invoke(LoadoutRules.SecondarySlot));
            Listen(_meleeSlotButton.onClick, () => SlotSelected?.Invoke(LoadoutRules.MeleeSlot));
            Listen(_setActivePresetButton.onClick, () => SetActiveClicked?.Invoke());
            Listen(_equipButton.onClick, () => EquipClicked?.Invoke());
        }

        protected override void OnUnbindView()
        {
            _unbound = true;
            _characterStage?.Dispose();
            _characterStage = null;
            ReleaseIconLeases();
            ClearSpawned(_spawnedCategoryTabs);
            ClearSpawned(_spawnedWeaponCards);
        }

        public void RenderSummary(in LoadoutSummaryState state)
        {
            if (_statusBannerText != null) SetText(_statusBannerText, state.StatusBanner);

            if (_presetTabButtons != null)
            {
                for (int i = 0; i < _presetTabButtons.Length; i++)
                {
                    bool viewing = i == state.ViewingPresetIndex;
                    bool isActive = i == state.ActivePresetIndex;
                    if (_presetTabTexts != null && i < _presetTabTexts.Length && _presetTabTexts[i] != null)
                    {
                        _presetTabTexts[i].text = isActive ? $"方案{i + 1} ★" : $"方案{i + 1}";
                        _presetTabTexts[i].color = viewing ? DarkText : LightText;
                    }
                    if (_presetTabButtons[i] != null && _presetTabButtons[i].image != null)
                        _presetTabButtons[i].image.color = viewing ? WhiteBlock : DarkBlock;
                }
            }

            _setActivePresetButton.interactable = state.SetActiveInteractable;
            SetText(_setActivePresetText, state.SetActiveLabel);

            SetText(_primarySlotValueText, state.PrimaryLabel);
            SetText(_secondarySlotValueText, state.SecondaryLabel);
            SetText(_meleeSlotValueText, state.MeleeLabel);
            SetText(_throwableSlotValueText, state.ThrowableLabel);

            if (_primarySlotHighlight != null)
                _primarySlotHighlight.color = state.SelectedSlot == LoadoutRules.PrimarySlot ? AccentCyan : DarkBlock;
            if (_secondarySlotHighlight != null)
                _secondarySlotHighlight.color = state.SelectedSlot == LoadoutRules.SecondarySlot ? AccentCyan : DarkBlock;
            if (_meleeSlotHighlight != null)
                _meleeSlotHighlight.color = state.SelectedSlot == LoadoutRules.MeleeSlot ? AccentCyan : DarkBlock;
        }

        public void RenderCategoryTabs(IReadOnlyList<LoadoutCategoryViewItem> items)
        {
            ClearSpawned(_spawnedCategoryTabs);
            if (_categoryTabsContainer == null || _categoryTabTemplate == null || items == null) return;

            for (int i = 0; i < items.Count; i++)
            {
                LoadoutCategoryViewItem item = items[i];
                GameObject go = UnityEngine.Object.Instantiate(_categoryTabTemplate.gameObject, _categoryTabsContainer, false);
                go.name = "Tab_Cat_" + item.Archetype;
                go.SetActive(true);
                _spawnedCategoryTabs.Add(go);
                NotifyDynamicSubtree(go.transform);

                var img = go.GetComponent<Image>();
                if (img != null) img.color = item.Selected ? WhiteBlock : DarkBlock;

                TMP_Text label = go.GetComponentInChildren<TMP_Text>(true);
                if (label != null)
                {
                    label.text = item.Label;
                    label.color = item.Selected ? DarkText : LightText;
                }

                var btn = go.GetComponent<Button>();
                int catSlot = item.Slot;
                string arch = item.Archetype;
                if (btn != null)
                    btn.onClick.AddListener(() => CategorySelected?.Invoke(catSlot, arch));
            }
        }

        public void RenderWeaponCards(IReadOnlyList<LoadoutWeaponCardViewItem> items,
            IWeaponCatalogService catalog, CancellationToken displayToken)
        {
            ReleaseIconLeases();
            ClearSpawned(_spawnedWeaponCards);
            if (_weaponListContainer == null || _weaponCardTemplate == null || items == null) return;

            int iconGen = ++_iconBatchGeneration;
            for (int i = 0; i < items.Count; i++)
            {
                LoadoutWeaponCardViewItem item = items[i];
                GameObject go = UnityEngine.Object.Instantiate(_weaponCardTemplate.gameObject, _weaponListContainer, false);
                go.name = "Card_Wep_" + item.WeaponDefId;
                go.SetActive(true);
                _spawnedWeaponCards.Add(go);
                NotifyDynamicSubtree(go.transform);

                var img = go.GetComponent<Image>();
                if (img != null) img.color = item.Selected ? SelectedCardBg : DarkBlock;

                Transform iconTf = go.transform.Find("Img_WeaponIcon");
                Image iconImg = iconTf != null ? iconTf.GetComponent<Image>() : null;
                if (iconImg != null)
                {
                    iconImg.sprite = null;
                    iconImg.color = new Color(1f, 1f, 1f, 0f);
                    if (catalog != null)
                        LoadCardIconAsync(catalog, item.WeaponDefId, iconImg, iconGen, displayToken).ForgetLogged("Page_LoadoutView.icon");
                }

                TMP_Text label = go.GetComponentInChildren<TMP_Text>(true);
                if (label != null)
                {
                    label.text = item.Equipped ? "[已装备]" : string.Empty;
                    label.color = item.Selected ? LightText : AccentCyan;
                }

                var btn = go.GetComponent<Button>();
                int wid = item.WeaponDefId;
                if (btn != null)
                    btn.onClick.AddListener(() => WeaponSelected?.Invoke(wid));
            }
        }

        public void RenderDetail(in LoadoutDetailViewState state)
        {
            SetText(_detailNameText, state.Name);
            SetText(_detailStatsText, state.StatsText);
            _equipButton.interactable = state.EquipInteractable;
            SetText(_equipButtonText, state.EquipButtonLabel);
        }

        public void ShowStageWeapon(int weaponDefId, IWeaponCatalogService catalog, CancellationToken displayToken)
            => _characterStage?.ShowWeapon(weaponDefId, catalog, displayToken);

        private async UniTask LoadCardIconAsync(IWeaponCatalogService catalog, int weaponDefId, Image target,
            int iconGen, CancellationToken ct)
        {
            IWeaponSpriteLease lease = null;
            try
            {
                lease = await catalog.LoadWeaponIconAsync(weaponDefId, ct);
            }
            catch (OperationCanceledException)
            {
                return;
            }
            if (_unbound || iconGen != _iconBatchGeneration || target == null || lease == null || lease.SpriteObject is not Sprite sprite)
            {
                lease?.Dispose();
                return;
            }
            _iconLeases.Add(lease);
            target.sprite = sprite;
            target.color = Color.white;
        }

        private void ReleaseIconLeases()
        {
            _iconBatchGeneration++;
            for (int i = 0; i < _iconLeases.Count; i++)
                _iconLeases[i]?.Dispose();
            _iconLeases.Clear();
        }

        private static void ClearSpawned(List<GameObject> list)
        {
            for (int i = 0; i < list.Count; i++)
                if (list[i] != null) UnityEngine.Object.Destroy(list[i]);
            list.Clear();
        }
    }
}
