using LiteFramework.Core.Event;
using LiteFramework.Services.Presentation;
using LiteFramework.Core.Scope;
using LiteSim.Combat.Config;
using System;
using LiteSim.Weapon;
using LiteGame.HotFramework.UI.Widgets;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace LiteGame.Battle.Hud.Presentation.Drivers
{
    /// <summary>
    /// 对局 HUD 面板表现组件：血条/弹药/武器读出。
    /// </summary>
    public sealed class BattleHudDriver : IPresentationComponent
    {
        public PresentationPhase Phase => PresentationPhase.Hud;
        public int Order => 10;

        public void Attach(IEventBus events, SubscriptionBag subscriptions) { }
        void IPresentationComponent.Tick(float deltaSeconds) => Tick();
        /// <summary>未装备（懒装备前/测试形态）时的弹匣占位（备弹读出随它一起收起）。</summary>
        public const string UnarmedAmmoPlaceholder = "--";

        private readonly IBattleReadModel _readModel;
        private readonly WeaponCatalog _weapons;
        private readonly CanvasGroup _panel;
        private readonly HpBar _hpBar;
        private readonly TextMeshProUGUI _ammoText;
        private readonly GameObject _reloadLabel;
        private readonly TextMeshProUGUI _reserveAmmoText;         // 可缺（缺件静默降级：不显示备弹读出）
        private readonly GameObject _slashSeparator;              // 可缺（同上；与备弹件同显隐）
        private readonly Image _currentWeaponIcon;                // 可缺（当前武器图标；缺件静默降级）
        private readonly TextMeshProUGUI _currentWeaponName;      // 可缺（当前武器名；缺件静默降级）
        private readonly Sprite[] _weaponIcons;                   // 下标 = WeaponDefId（或退回装备槽）
        private readonly Func<int> _weaponDefIdOf;                // 可选：当前装备武器定义 Id 读口
        private readonly Func<int, string> _weaponNameOf;         // 可选：WeaponDefId → 展示名
        private int _lastHp = int.MinValue;
        private int _lastAmmo = int.MinValue;
        private int _lastReserve = int.MinValue;
        private int _lastWeaponIconKey = int.MinValue;
        private bool _lastReload;
        private bool _lastVisible = true;
        private bool _disposed;

        public BattleHudDriver(IBattleReadModel readModel,
            CanvasGroup panel, HpBar hpBar, TextMeshProUGUI ammoText, GameObject reloadLabel,
            TextMeshProUGUI reserveAmmoText = null, GameObject slashSeparator = null,
            Image currentWeaponIcon = null, Sprite[] weaponIcons = null,
            Func<int> weaponDefIdOf = null,
            TextMeshProUGUI currentWeaponName = null, Func<int, string> weaponNameOf = null,
            WeaponCatalog weapons = null)
        {
            _readModel = readModel ?? throw new ArgumentNullException(nameof(readModel));
            _weapons = weapons ?? WeaponCatalogPort.Loaded;
            _panel = panel ?? throw new ArgumentNullException(nameof(panel));
            _hpBar = hpBar ?? throw new ArgumentNullException(nameof(hpBar));
            _ammoText = ammoText ?? throw new ArgumentNullException(nameof(ammoText));
            _reloadLabel = reloadLabel;                    // null = 场景缺标签件（静默降级：不显示换弹态）
            _reserveAmmoText = reserveAmmoText;            // null = 缺备弹件（静默降级：只显当前弹匣）
            _slashSeparator = slashSeparator;              // null = 缺分隔符件（同上）
            _currentWeaponIcon = currentWeaponIcon;        // null = 缺武器图标件（静默降级）
            _currentWeaponName = currentWeaponName;        // null = 缺武器名件（静默降级）
            _weaponIcons = weaponIcons;
            _weaponDefIdOf = weaponDefIdOf;
            _weaponNameOf = weaponNameOf;
        }

        /// <summary>每渲染帧（视图状态的消费者——同拍准心/激光）。</summary>
        public void Tick()
        {
            if (_disposed) return;

            bool visible = _readModel.TryGetLocalPlayer(out BattleLocalPlayerFacts local);
            if (visible != _lastVisible)
            {
                _lastVisible = visible;
                _panel.alpha = visible ? 1f : 0f;          // 整组显隐（CanvasGroup——无 SetActive 重建）
            }
            if (!visible) return;

            if (local.Hp != _lastHp)
            {
                _lastHp = local.Hp;
                _hpBar.Set(local.Hp, CombatConfigPort.EntityHp);   // HpBar 控件 API（前条瞬时 + 后条延迟滑落）
            }

            if (local.WeaponSlot < 0)
            {
                UpdateWeaponIcon(-1);
                SetAmmoVisible(true);
                if (_lastAmmo != -1)
                {
                    _lastAmmo = -1;
                    _ammoText.SetText(UnarmedAmmoPlaceholder);   // 未装备（懒装备前/测试形态）
                }
                SetReserveSuffix(false);                   // 备弹读出随 "--" 一起收起（不显示陈旧备弹）
                SetReload(false);
                return;
            }

            UpdateWeaponIcon(local.WeaponSlot);
            int activeDefId = _weaponDefIdOf != null ? _weaponDefIdOf() : local.WeaponSlot;
            bool isMelee = activeDefId >= 0
                && _weapons != null
                && _weapons.TryGet(activeDefId, out WeaponDef activeDef)
                && activeDef.IsMelee;
            if (isMelee)
            {
                SetAmmoVisible(false);
                SetReserveSuffix(false);
                SetReload(false);
                return;
            }

            SetAmmoVisible(true);
            if (local.MagAmmo != _lastAmmo)
            {
                _lastAmmo = local.MagAmmo;
                _ammoText.SetText("{0}", local.MagAmmo);
            }
            UpdateReserve(local.ReserveAmmo);
            SetReload(local.Reloading);
        }

        private void SetAmmoVisible(bool on)
        {
            if (_ammoText != null && _ammoText.gameObject.activeSelf != on)
                _ammoText.gameObject.SetActive(on);
        }

        /// <summary>剩余备弹读出（本人私有面 <see cref="WeaponState.ReserveAmmo"/>——换弹从备弹扣、
        /// 随消耗递减）：值变化才写，装备态显示「/ 备弹」。</summary>
        private void UpdateReserve(int reserve)
        {
            if (reserve != _lastReserve)
            {
                _lastReserve = reserve;
                if (_reserveAmmoText != null) _reserveAmmoText.SetText("{0}", reserve);
            }
            SetReserveSuffix(true);
        }

        /// <summary>备弹读出（备弹件 ＋ 分隔符）整组显隐——两件同开同关（缺件静默跳过）。</summary>
        private void SetReserveSuffix(bool on)
        {
            if (_reserveAmmoText != null && _reserveAmmoText.gameObject.activeSelf != on)
                _reserveAmmoText.gameObject.SetActive(on);
            if (_slashSeparator != null && _slashSeparator.activeSelf != on)
                _slashSeparator.SetActive(on);
        }

        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true;
            if (_panel != null) _panel.alpha = 0f;                             // 离场归零（不残留半透明面板）
        }

        private void SetReload(bool reloading)
        {
            if (_reloadLabel == null || reloading == _lastReload) return;
            _lastReload = reloading;
            _reloadLabel.SetActive(reloading);
        }

        private void UpdateWeaponIcon(int weaponSlot)
        {
            int key = weaponSlot < 0 ? -1 : (_weaponDefIdOf != null ? _weaponDefIdOf() : weaponSlot);
            if (key == _lastWeaponIconKey) return;
            _lastWeaponIconKey = key;

            if (_currentWeaponName != null)
                _currentWeaponName.text = key >= 0 && _weaponNameOf != null ? (_weaponNameOf(key) ?? string.Empty) : string.Empty;

            if (_currentWeaponIcon == null) return;
            Sprite sprite = key >= 0 && _weaponIcons != null && key < _weaponIcons.Length
                ? _weaponIcons[key]
                : null;
            if (sprite != null)
            {
                _currentWeaponIcon.sprite = sprite;
                _currentWeaponIcon.enabled = true;
            }
            else
            {
                _currentWeaponIcon.enabled = false;
            }
        }
    }
}
