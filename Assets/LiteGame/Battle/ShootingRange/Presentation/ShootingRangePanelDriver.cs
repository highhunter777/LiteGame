using System;
using LiteFramework.Core.Event;
using LiteFramework.Services.Presentation;
using LiteFramework.Core.Scope;
using LiteGame.Battle.Combat.Input.Logic;
using LiteGame.Battle.Combat.Input.Presentation;
using LiteGame.Battle.Session.Local.Logic.Contracts;
using UnityEngine.UI;

namespace LiteGame.Battle.ShootingRange.Presentation
{
    /// <summary>
    /// 产品级单人靶场训练面板表现组件（驱动 <c>Hud_ShootingRangePanel.prefab</c>；按 CapsLock 或点击角标展开/收起）。
    /// </summary>
    internal sealed class ShootingRangePanelDriver : IPresentationComponent
    {
        public PresentationPhase Phase => PresentationPhase.Hud;
        public int Order => 80;

        public void Attach(IEventBus events, SubscriptionBag subscriptions) { }
        void IPresentationComponent.Tick(float deltaSeconds) => Tick();
        private const string BlockerName = "ShootingRangePanel";

        private readonly IShootingRangeControl _control;
        private readonly InputService _input;
        private readonly ShootingRangePanelView _view;
        private bool _expanded;
        private bool _disposed;
        private int _lastBotCount = -1;
        private bool _lastBotsCanFire;
        private bool _lastInfiniteAmmo;
        private bool _lastNoDeath;
        private bool _hasCachedState;
        private string _lastSlot0Label;
        private string _lastSlot1Label;

        public ShootingRangePanelDriver(IShootingRangeControl control, InputService input, ShootingRangePanelView view)
        {
            _control = control ?? throw new ArgumentNullException(nameof(control));
            _input = input;
            _view = view;
            if (_view == null) return;

            _view.gameObject.SetActive(true);
            if (_view.BodyRoot != null) _view.BodyRoot.SetActive(false);

            Bind(_view.ToggleButton, ToggleExpanded);
            Bind(_view.SpawnBotButton, () => { _control.SpawnBot(); RefreshLabels(); });
            Bind(_view.ClearBotsButton, () => { _control.ClearBots(); RefreshLabels(); });
            Bind(_view.BotFireButton, () => { _control.SetBotsCanFire(!_control.BotsCanFire); RefreshLabels(); });
            Bind(_view.InfiniteAmmoButton, () => { _control.SetInfiniteAmmo(!_control.InfiniteAmmo); RefreshLabels(); });
            Bind(_view.NoDeathButton, () => { _control.SetNoDeath(!_control.NoDeath); RefreshLabels(); });
            Bind(_view.RefillButton, () => { _control.RefillPlayer(); RefreshLabels(); });
            Bind(_view.TestProtectionButton, () => { _control.TriggerProtection(5f); RefreshLabels(); });
            Bind(_view.ResetRangeButton, () => { _control.ResetRange(); RefreshLabels(); });
            // 靶场换枪已统一收口到局内 [B] 键武器选择面板，旧轮询换枪按钮退役隐藏。
            if (_view.Slot0WeaponButton != null) _view.Slot0WeaponButton.gameObject.SetActive(false);
            if (_view.Slot1WeaponButton != null) _view.Slot1WeaponButton.gameObject.SetActive(false);

            _input?.RegisterBlocker(new InputBlocker.BlockerKey(BlockerName, "TrainingPanelOpen"), () => _expanded);
            RefreshLabels();
        }

        public void Tick()
        {
            if (_disposed || _view == null) return;
            if (_input?.Source is ITrainingPanelHotkeyDevice hotkey && hotkey.TrainingPanelTogglePressed)
                ToggleExpanded();
            if (_expanded) RefreshLabels();
        }

        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true;
            _expanded = false;
            _input?.UnregisterBlocker(BlockerName);
            if (_view == null) return;

            Clear(_view.ToggleButton);
            Clear(_view.SpawnBotButton);
            Clear(_view.ClearBotsButton);
            Clear(_view.BotFireButton);
            Clear(_view.InfiniteAmmoButton);
            Clear(_view.NoDeathButton);
            Clear(_view.RefillButton);
            Clear(_view.TestProtectionButton);
            Clear(_view.ResetRangeButton);
            Clear(_view.Slot0WeaponButton);
            Clear(_view.Slot1WeaponButton);
            if (_view.BodyRoot != null) _view.BodyRoot.SetActive(false);
            _view.gameObject.SetActive(false);
        }

        private void ToggleExpanded()
        {
            if (_disposed || _view == null) return;
            _expanded = !_expanded;
            if (_view.BodyRoot != null) _view.BodyRoot.SetActive(_expanded);
            if (_expanded) RefreshLabels();
        }

        private void RefreshLabels()
        {
            if (_disposed || _view == null) return;
            int botCount = _control.BotCount;
            bool botsCanFire = _control.BotsCanFire;
            bool infiniteAmmo = _control.InfiniteAmmo;
            bool noDeath = _control.NoDeath;
            string slot0 = _control.GetSlotWeaponLabel(0);
            string slot1 = _control.GetSlotWeaponLabel(1);

            if (!_hasCachedState || _lastBotCount != botCount)
            {
                _lastBotCount = botCount;
                if (_view.BotCountText != null) _view.BotCountText.text = $"SYS // BOT {botCount} / {_control.MaxBots}";
            }
            if (!_hasCachedState || _lastBotsCanFire != botsCanFire)
            {
                _lastBotsCanFire = botsCanFire;
                if (_view.BotFireBtnText != null) _view.BotFireBtnText.text = botsCanFire ? "Bot 反击: 开" : "Bot 反击: 关";
            }
            if (!_hasCachedState || _lastInfiniteAmmo != infiniteAmmo)
            {
                _lastInfiniteAmmo = infiniteAmmo;
                if (_view.InfiniteAmmoBtnText != null) _view.InfiniteAmmoBtnText.text = infiniteAmmo ? "无限弹药: 开" : "无限弹药: 关";
            }
            if (!_hasCachedState || _lastNoDeath != noDeath)
            {
                _lastNoDeath = noDeath;
                if (_view.NoDeathBtnText != null) _view.NoDeathBtnText.text = noDeath ? "免死训练: 开" : "免死训练: 关";
            }
            if (!_hasCachedState || !string.Equals(_lastSlot0Label, slot0, StringComparison.Ordinal))
            {
                _lastSlot0Label = slot0;
                if (_view.Slot0WeaponBtnText != null) _view.Slot0WeaponBtnText.text = "主槽: " + slot0;
            }
            if (!_hasCachedState || !string.Equals(_lastSlot1Label, slot1, StringComparison.Ordinal))
            {
                _lastSlot1Label = slot1;
                if (_view.Slot1WeaponBtnText != null) _view.Slot1WeaponBtnText.text = "副槽: " + slot1;
            }
            _hasCachedState = true;
        }

        private static void Bind(Button btn, Action onClick)
        {
            if (btn == null) return;
            btn.onClick.RemoveAllListeners();
            btn.onClick.AddListener(() => onClick());
        }

        private static void Clear(Button btn)
        {
            if (btn != null) btn.onClick.RemoveAllListeners();
        }
    }
}
