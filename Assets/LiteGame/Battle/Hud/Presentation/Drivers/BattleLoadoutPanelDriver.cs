using System;
using System.Collections.Generic;
using Cysharp.Threading.Tasks;
using LiteFramework.Adapters.Unity;
using LiteFramework.Core.Event;
using LiteFramework.Services.Presentation;
using LiteFramework.Core.Scope;
using LiteFramework.Services.Content.Loading;
using LiteGame.Battle.Combat.Input.Logic;
using LiteGame.Battle.Combat.Input.Presentation;
using LiteGame.Battle.Combat.Weapons.Presentation;
using LiteSim.Pipeline;
using LiteSim.Weapon;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace LiteGame.Battle.Hud.Presentation.Drivers
{
    /// <summary>
    /// 局内武器选择浮层表现组件：
    /// 展开时经 <see cref="InputService"/> 登记拦截源解锁鼠标并阻断移动/开火，点击武器立即排入权威选枪离散意图。
    /// </summary>
    internal sealed class BattleLoadoutPanelDriver : IPresentationComponent
    {
        public PresentationPhase Phase => PresentationPhase.Hud;
        public int Order => 70;

        public void Attach(IEventBus events, SubscriptionBag subscriptions) { }
        void IPresentationComponent.Tick(float deltaSeconds) => Tick();
        private const string BlockerName = "LoadoutPanel";
        private const string WeaponIconDir = LiteGame.App.Contracts.AssetKeys.UI.WeaponIconDir;

        private static readonly Color AccentCyan = new Color(0f, 0.698f, 1f, 1f);
        private static readonly Color MutedBar = new Color(0.18f, 0.22f, 0.28f, 0.75f);
        private static readonly Color TabSelectedBg = new Color(0.94f, 0.95f, 0.96f, 0.96f);
        private static readonly Color TabUnselectedBg = new Color(0.12f, 0.15f, 0.20f, 0.92f);
        private static readonly Color TabSelectedText = new Color(0.055f, 0.067f, 0.086f, 1f);
        private static readonly Color TabUnselectedText = new Color(0.86f, 0.90f, 0.95f, 1f);
        private static readonly Color CardEquippedBg = new Color(0.11f, 0.24f, 0.34f, 0.96f);
        private static readonly Color CardNormalBg = new Color(0.10f, 0.13f, 0.18f, 0.94f);

        private readonly struct CategoryTabEntry
        {
            public readonly int Slot;
            public readonly string Archetype;
            public readonly Button Button;
            public readonly Image Background;
            public readonly TMP_Text Label;

            public CategoryTabEntry(int slot, string archetype, Button button, Image background, TMP_Text label)
            {
                Slot = slot;
                Archetype = archetype;
                Button = button;
                Background = background;
                Label = label;
            }
        }

        private readonly struct WeaponCardEntry
        {
            public readonly int WeaponDefId;
            public readonly int Slot;
            public readonly Button Button;
            public readonly Image Background;
            public readonly Image Highlight;
            public readonly TMP_Text EquippedBadge;

            public WeaponCardEntry(int weaponDefId, int slot, Button button, Image background, Image highlight, TMP_Text equippedBadge)
            {
                WeaponDefId = weaponDefId;
                Slot = slot;
                Button = button;
                Background = background;
                Highlight = highlight;
                EquippedBadge = equippedBadge;
            }
        }

        private readonly IBattleReadModel _model;
        private readonly InputService _input;
        private readonly BattleLoadoutPanelView _view;
        private readonly WeaponPresentationCatalog _catalog;
        private readonly IContentService _content;

        private readonly List<CategoryTabEntry> _categoryTabs = new List<CategoryTabEntry>();
        private readonly List<WeaponCardEntry> _weaponCards = new List<WeaponCardEntry>();
        private readonly List<GameObject> _spawnedTabs = new List<GameObject>();
        private readonly List<GameObject> _spawnedCards = new List<GameObject>();
        private readonly Dictionary<int, AssetLease<Sprite>> _iconCache = new Dictionary<int, AssetLease<Sprite>>(16);
        private readonly HashSet<int> _iconLoading = new HashSet<int>();

        private const float CanChangeCloseDebounceSec = 0.35f;
        private const float PendingSelectionGraceSec = 0.60f;

        private int _activeSlot = LoadoutRules.PrimarySlot;
        private string _activeCategory;
        private bool _open;
        private bool _disposed;
        private bool _lastHintVisible;
        private int _lastHintStateKey = int.MinValue;
        private int _lastStatusStateKey = int.MinValue;
        private int _lastPrimaryId = int.MinValue;
        private int _lastSecondaryId = int.MinValue;
        private int _meleeDefId = -1;
        private float _cannotChangeSince = -1f;
        private int _pendingPrimaryId = int.MinValue;
        private float _pendingPrimaryUntil = -1f;
        private int _pendingSecondaryId = int.MinValue;
        private float _pendingSecondaryUntil = -1f;
        private int _lastDisplayedPhaseKind = -1;
        private int _lastDisplayedSeconds = int.MaxValue;

        public BattleLoadoutPanelDriver(IBattleReadModel model, InputService input, BattleLoadoutPanelView view,
            WeaponPresentationCatalog catalog = null, IContentService content = null)
        {
            _model = model ?? throw new ArgumentNullException(nameof(model));
            _input = input;
            _view = view;
            _catalog = catalog ?? WeaponPresentationCatalog.Default;
            _content = content;
            if (_view == null) return;

            _view.gameObject.SetActive(true);
            if (_view.BodyRoot != null) _view.BodyRoot.SetActive(false);
            if (_view.HintRoot != null) _view.HintRoot.SetActive(false);
            if (_view.CategoryTabTemplate != null) _view.CategoryTabTemplate.gameObject.SetActive(false);
            if (_view.WeaponCardTemplate != null) _view.WeaponCardTemplate.gameObject.SetActive(false);

            if (_view.CloseButton != null)
            {
                _view.CloseButton.onClick.RemoveAllListeners();
                _view.CloseButton.onClick.AddListener(ClosePanel);
            }
            if (_view.PrimarySlotButton != null)
            {
                _view.PrimarySlotButton.onClick.RemoveAllListeners();
                _view.PrimarySlotButton.onClick.AddListener(() => FocusSlotCategory(LoadoutRules.PrimarySlot, _lastPrimaryId));
            }
            if (_view.SecondarySlotButton != null)
            {
                _view.SecondarySlotButton.onClick.RemoveAllListeners();
                _view.SecondarySlotButton.onClick.AddListener(() => FocusSlotCategory(LoadoutRules.SecondarySlot, _lastSecondaryId));
            }

            InitMeleeSlot();
            BuildCategoryTabs();
            _input?.RegisterBlocker(new InputBlocker.BlockerKey(BlockerName, "LoadoutPanelOpen"), () => _open);
        }

        public void Tick()
        {
            if (_disposed || _view == null) return;

            bool hasFacts = _model.TryGetLocalLoadout(out BattleLoadoutFacts facts);
            bool canChange = hasFacts && facts.CanChange;
            float now = Time.unscaledTime;

            if (!canChange)
            {
                if (_open)
                {
                    if (_cannotChangeSince < 0f) _cannotChangeSince = now;
                    if (now - _cannotChangeSince < CanChangeCloseDebounceSec) return;
                    ClosePanel();
                }
                _cannotChangeSince = -1f;
                SetHintVisible(false);
                return;
            }
            _cannotChangeSince = -1f;

            if (_input?.Source is ILoadoutPanelHotkeyDevice hotkey && hotkey.LoadoutPanelTogglePressed)
                SetOpen(!_open);

            SetHintVisible(!_open);
            if (!_open)
                UpdateHintText(in facts);
            else
                UpdatePanelContent(in facts);
        }

        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true;
            _open = false;
            _input?.UnregisterBlocker(BlockerName);

            foreach (var kv in _iconCache) kv.Value?.Dispose();
            _iconCache.Clear();
            _iconLoading.Clear();

            if (_view == null) return;
            if (_view.CloseButton != null) _view.CloseButton.onClick.RemoveAllListeners();
            if (_view.PrimarySlotButton != null) _view.PrimarySlotButton.onClick.RemoveAllListeners();
            if (_view.SecondarySlotButton != null) _view.SecondarySlotButton.onClick.RemoveAllListeners();

            ClearSpawned(_spawnedTabs);
            ClearSpawned(_spawnedCards);
            _categoryTabs.Clear();
            _weaponCards.Clear();

            if (_view.BodyRoot != null) _view.BodyRoot.SetActive(false);
            if (_view.HintRoot != null) _view.HintRoot.SetActive(false);
            _view.gameObject.SetActive(false);
        }

        private void InitMeleeSlot()
        {
            IReadOnlyList<WeaponVisualSpec> specs = _catalog.Specs;
            for (int i = 0; i < specs.Count; i++)
            {
                if (specs[i].Slot == LoadoutRules.MeleeSlot)
                {
                    _meleeDefId = specs[i].WeaponDefId;
                    if (_view.MeleeSlotName != null) _view.MeleeSlotName.text = specs[i].DisplayName;
                    BindIconAsync(_meleeDefId, _view.MeleeSlotIcon).ForgetLogged("LoadoutPanel.meleeIcon");
                    break;
                }
            }
        }

        private void BuildCategoryTabs()
        {
            ClearSpawned(_spawnedTabs);
            _categoryTabs.Clear();
            if (_view.CategoryTabsContainer == null || _view.CategoryTabTemplate == null) return;

            IReadOnlyList<WeaponCategorySpec> cats = _catalog.Categories;
            for (int i = 0; i < cats.Count; i++)
            {
                WeaponCategorySpec cat = cats[i];
                if (!LoadoutRules.IsConfigurableSlot(cat.Slot)) continue; // 局内换枪仅显示可切换的主武+手枪分类

                GameObject go = UnityEngine.Object.Instantiate(_view.CategoryTabTemplate.gameObject, _view.CategoryTabsContainer, false);
                go.name = "Tab_" + cat.Archetype;
                go.SetActive(true);
                _spawnedTabs.Add(go);

                var btn = go.GetComponent<Button>();
                var bg = go.GetComponent<Image>();
                TMP_Text label = go.GetComponentInChildren<TMP_Text>(true);
                if (label != null) label.text = CategoryDisplayName(cat.Archetype);

                int slot = cat.Slot;
                string arch = cat.Archetype;
                if (btn != null)
                {
                    btn.onClick.RemoveAllListeners();
                    btn.onClick.AddListener(() => SelectCategory(slot, arch));
                }
                _categoryTabs.Add(new CategoryTabEntry(slot, arch, btn, bg, label));
            }

            if (_categoryTabs.Count > 0)
                SelectCategory(_categoryTabs[0].Slot, _categoryTabs[0].Archetype);
        }

        private void FocusSlotCategory(int slot, int equippedWeaponId)
        {
            if (equippedWeaponId >= 0 && _catalog.TryGet(equippedWeaponId, out WeaponVisualSpec spec))
            {
                for (int i = 0; i < _categoryTabs.Count; i++)
                {
                    if (_categoryTabs[i].Slot == slot
                        && string.Equals(_categoryTabs[i].Archetype, spec.Archetype, StringComparison.OrdinalIgnoreCase))
                    {
                        SelectCategory(slot, spec.Archetype);
                        return;
                    }
                }
            }
            for (int i = 0; i < _categoryTabs.Count; i++)
            {
                if (_categoryTabs[i].Slot == slot)
                {
                    SelectCategory(slot, _categoryTabs[i].Archetype);
                    return;
                }
            }
        }

        private void SelectCategory(int slot, string archetype)
        {
            _activeSlot = slot;
            _activeCategory = archetype;

            for (int i = 0; i < _categoryTabs.Count; i++)
            {
                CategoryTabEntry tab = _categoryTabs[i];
                bool selected = tab.Slot == slot && string.Equals(tab.Archetype, archetype, StringComparison.OrdinalIgnoreCase);
                if (tab.Background != null) tab.Background.color = selected ? TabSelectedBg : TabUnselectedBg;
                if (tab.Label != null) tab.Label.color = selected ? TabSelectedText : TabUnselectedText;
            }

            RefreshLeftSlotHighlights();
            RebuildWeaponGrid();
        }

        private void RebuildWeaponGrid()
        {
            ClearSpawned(_spawnedCards);
            _weaponCards.Clear();
            if (_view.WeaponGridContainer == null || _view.WeaponCardTemplate == null) return;

            IReadOnlyList<WeaponVisualSpec> specs = _catalog.Specs;
            for (int i = 0; i < specs.Count; i++)
            {
                WeaponVisualSpec spec = specs[i];
                if (spec.Slot != _activeSlot) continue;
                if (!string.IsNullOrEmpty(_activeCategory)
                    && !string.Equals(spec.Archetype, _activeCategory, StringComparison.OrdinalIgnoreCase))
                    continue;

                GameObject go = UnityEngine.Object.Instantiate(_view.WeaponCardTemplate.gameObject, _view.WeaponGridContainer, false);
                go.name = "Card_Wep_" + spec.WeaponDefId;
                go.SetActive(true);
                _spawnedCards.Add(go);

                var btn = go.GetComponent<Button>();
                var bg = go.GetComponent<Image>();
                Image highlight = FindChildComponent<Image>(go.transform, "Img_Highlight");
                Image iconImg = FindChildComponent<Image>(go.transform, "Img_WeaponIcon");
                TMP_Text nameTxt = FindChildComponent<TMP_Text>(go.transform, "Txt_WeaponName");
                TMP_Text statsTxt = FindChildComponent<TMP_Text>(go.transform, "Txt_WeaponStats");
                TMP_Text badgeTxt = FindChildComponent<TMP_Text>(go.transform, "Txt_EquippedBadge");

                if (nameTxt != null) nameTxt.text = spec.DisplayName;
                if (statsTxt != null) statsTxt.text = FormatCompactStats(spec);
                if (iconImg != null) BindIconAsync(spec.WeaponDefId, iconImg).ForgetLogged("LoadoutPanel.cardIcon");

                int slot = spec.Slot;
                int defId = spec.WeaponDefId;
                if (btn != null)
                {
                    btn.onClick.RemoveAllListeners();
                    btn.onClick.AddListener(() => OnWeaponClicked(slot, defId));
                }

                _weaponCards.Add(new WeaponCardEntry(defId, slot, btn, bg, highlight, badgeTxt));
            }

            RefreshCardEquippedStates();
        }

        private void RefreshLeftSlotHighlights()
        {
            if (_view.PrimarySlotHighlight != null)
                _view.PrimarySlotHighlight.color = _activeSlot == LoadoutRules.PrimarySlot ? AccentCyan : MutedBar;
            if (_view.SecondarySlotHighlight != null)
                _view.SecondarySlotHighlight.color = _activeSlot == LoadoutRules.SecondarySlot ? AccentCyan : MutedBar;
        }

        private void RefreshCardEquippedStates()
        {
            for (int i = 0; i < _weaponCards.Count; i++)
            {
                WeaponCardEntry card = _weaponCards[i];
                int equippedId = card.Slot == LoadoutRules.PrimarySlot ? _lastPrimaryId : _lastSecondaryId;
                bool equipped = card.WeaponDefId == equippedId;
                if (card.Background != null) card.Background.color = equipped ? CardEquippedBg : CardNormalBg;
                if (card.Highlight != null) card.Highlight.color = equipped ? AccentCyan : MutedBar;
                if (card.EquippedBadge != null) card.EquippedBadge.gameObject.SetActive(equipped);
            }
        }

        private void UpdateLeftSlotDisplay(int weaponId, Image iconImg, TMP_Text nameTxt, TMP_Text statsTxt)
        {
            if (_catalog.TryGet(weaponId, out WeaponVisualSpec spec))
            {
                if (nameTxt != null) nameTxt.text = spec.DisplayName;
                if (statsTxt != null) statsTxt.text = FormatCompactStats(spec);
                if (iconImg != null) BindIconAsync(weaponId, iconImg).ForgetLogged("LoadoutPanel.slotIcon");
            }
            else
            {
                if (nameTxt != null) nameTxt.text = $"武器 #{weaponId}";
                if (statsTxt != null) statsTxt.text = string.Empty;
            }
        }

        private async UniTask BindIconAsync(int weaponDefId, Image target)
        {
            if (target == null || _content == null) return;
            if (_iconCache.TryGetValue(weaponDefId, out AssetLease<Sprite> cached) && cached != null && cached.Asset != null)
            {
                target.sprite = cached.Asset;
                target.color = Color.white;
                return;
            }

            target.color = new Color(1f, 1f, 1f, 0f);
            if (!_catalog.TryGet(weaponDefId, out WeaponVisualSpec spec) || string.IsNullOrWhiteSpace(spec.IconName))
                return;

            string primaryPath = spec.IconName.Contains("/") ? spec.IconName : $"{WeaponIconDir}/{spec.IconName}.png";
            AssetLease<Sprite> lease = await TryAcquireSpriteAsync(primaryPath);

            if (_disposed || lease == null || lease.Asset == null)
            {
                lease?.Dispose();
                return;
            }

            if (_iconCache.ContainsKey(weaponDefId))
            {
                lease.Dispose();
                lease = _iconCache[weaponDefId];
            }
            else
            {
                _iconCache[weaponDefId] = lease;
            }

            if (target != null && lease != null && lease.Asset != null)
            {
                target.sprite = lease.Asset;
                target.color = Color.white;
            }
        }

        private async UniTask<AssetLease<Sprite>> TryAcquireSpriteAsync(string location)
        {
            try
            {
                AssetLease<Sprite> lease = await _content.AcquireAsync<Sprite>(location);
                if (lease != null && lease.Asset != null) return lease;
                lease?.Dispose();
                return null;
            }
            catch
            {
                return null;
            }
        }

        private void SetOpen(bool open)
        {
            if (_open == open) return;
            _open = open;
            if (_view.BodyRoot != null) _view.BodyRoot.SetActive(_open);
            if (_open)
            {
                _lastStatusStateKey = int.MinValue;
                _lastPrimaryId = int.MinValue;
                _lastSecondaryId = int.MinValue;
            }
        }

        private void ClosePanel() => SetOpen(false);

        private void SetHintVisible(bool visible)
        {
            if (_lastHintVisible == visible) return;
            _lastHintVisible = visible;
            if (_view.HintRoot != null) _view.HintRoot.SetActive(visible);
            if (!visible) _lastHintStateKey = int.MinValue;
        }

        private int SmoothCountdownSeconds(in BattleLoadoutFacts facts)
        {
            int raw = facts.RemainingFrames > 0
                ? (facts.RemainingFrames + SimConstants.TickRate - 1) / SimConstants.TickRate
                : -1;
            int phaseKind = facts.IsWarmup ? 1 : (facts.IsDead ? 2 : 3);
            if (phaseKind != _lastDisplayedPhaseKind || raw < 0 || _lastDisplayedSeconds == int.MaxValue || raw >= _lastDisplayedSeconds + 2)
            {
                _lastDisplayedPhaseKind = phaseKind;
                _lastDisplayedSeconds = raw < 0 ? int.MaxValue : raw;
                return raw;
            }
            if (raw < _lastDisplayedSeconds)
                _lastDisplayedSeconds = raw;
            return _lastDisplayedSeconds;
        }

        private void UpdateHintText(in BattleLoadoutFacts facts)
        {
            if (_view.HintText == null) return;
            int seconds = SmoothCountdownSeconds(in facts);
            int key = (facts.IsWarmup ? 10000 : (facts.IsDead ? 20000 : 30000)) + seconds;
            if (key == _lastHintStateKey) return;
            _lastHintStateKey = key;

            if (facts.IsWarmup)
                _view.HintText.text = "按 [B] 更换武器 · 热身自由配装";
            else if (facts.IsDead)
                _view.HintText.text = "按 [B] 预选下命武器";
            else if (seconds < 0)
                _view.HintText.text = "按 [B] 更换武器 · 靶场自由配装";
            else
                _view.HintText.text = $"按 [B] 更换武器 · 剩余 {seconds}s";
        }

        private void UpdatePanelContent(in BattleLoadoutFacts facts)
        {
            float now = Time.unscaledTime;
            if (_view.StatusText != null)
            {
                int seconds = SmoothCountdownSeconds(in facts);
                int key = (facts.IsWarmup ? 10000 : (facts.IsDead ? 20000 : 30000)) + seconds;
                if (key != _lastStatusStateKey)
                {
                    _lastStatusStateKey = key;
                    if (facts.IsWarmup)
                        _view.StatusText.text = "SYS // ARMORY  ·  热身自由配装";
                    else if (facts.IsDead)
                        _view.StatusText.text = "SYS // ARMORY  ·  阵亡预选（复活生效）";
                    else if (seconds < 0)
                        _view.StatusText.text = "SYS // ARMORY  ·  靶场自由配装";
                    else
                        _view.StatusText.text = $"SYS // ARMORY  ·  剩余 {seconds:00}s";
                }
            }

            int displayPrimary = facts.PrimaryWeaponId;
            if (_pendingPrimaryId != int.MinValue)
            {
                if (displayPrimary == _pendingPrimaryId || now >= _pendingPrimaryUntil)
                    _pendingPrimaryId = int.MinValue;
                else
                    displayPrimary = _pendingPrimaryId;
            }

            int displaySecondary = facts.SecondaryWeaponId;
            if (_pendingSecondaryId != int.MinValue)
            {
                if (displaySecondary == _pendingSecondaryId || now >= _pendingSecondaryUntil)
                    _pendingSecondaryId = int.MinValue;
                else
                    displaySecondary = _pendingSecondaryId;
            }

            bool changed = false;
            if (_lastPrimaryId != displayPrimary)
            {
                _lastPrimaryId = displayPrimary;
                UpdateLeftSlotDisplay(_lastPrimaryId, _view.PrimarySlotIcon, _view.PrimarySlotName, _view.PrimarySlotStats);
                changed = true;
            }
            if (_lastSecondaryId != displaySecondary)
            {
                _lastSecondaryId = displaySecondary;
                UpdateLeftSlotDisplay(_lastSecondaryId, _view.SecondarySlotIcon, _view.SecondarySlotName, _view.SecondarySlotStats);
                changed = true;
            }
            if (changed) RefreshCardEquippedStates();
        }

        private void OnWeaponClicked(int weaponSlot, int weaponDefId)
        {
            if (_disposed) return;
            float until = Time.unscaledTime + PendingSelectionGraceSec;
            if (weaponSlot == LoadoutRules.PrimarySlot)
            {
                _pendingPrimaryId = weaponDefId;
                _pendingPrimaryUntil = until;
            }
            else if (weaponSlot == LoadoutRules.SecondarySlot)
            {
                _pendingSecondaryId = weaponDefId;
                _pendingSecondaryUntil = until;
            }
            _input?.EnqueueLoadoutSelect(weaponSlot, weaponDefId);
        }

        private static string FormatCompactStats(WeaponVisualSpec spec)
            => spec.MagazineSize > 0
                ? $"伤害 {spec.Damage}  ·  {spec.Rpm} RPM  ·  {spec.MagazineSize}发"
                : $"伤害 {spec.Damage}  ·  射程 {spec.Range:F0}m";

        private static string CategoryDisplayName(string archetype)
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

        private static T FindChildComponent<T>(Transform root, string childName) where T : Component
        {
            Transform t = root.Find(childName);
            return t != null ? t.GetComponent<T>() : null;
        }

        private static void ClearSpawned(List<GameObject> list)
        {
            for (int i = 0; i < list.Count; i++)
                if (list[i] != null) UnityEngine.Object.Destroy(list[i]);
            list.Clear();
        }
    }
}
