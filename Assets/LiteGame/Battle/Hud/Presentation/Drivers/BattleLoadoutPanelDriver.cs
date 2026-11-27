using System;
using LiteGame.Battle.Combat.Input.Logic;
using LiteGame.Battle.Combat.Input.Presentation;
using LiteGame.HotFramework.UI.Pages;
using LiteSim.Pipeline;
using UnityEngine;
using UnityEngine.UI;

namespace LiteGame.Battle.Hud.Presentation.Drivers
{
    /// <summary>
    /// 死斗局内武器选择浮层驱动：热身期不限时、正式期死亡 3s 与复活后 10s 内按 B 键开关；
    /// 展开时经 <see cref="InputService"/> 登记拦截源解锁鼠标并阻断移动/开火，点击武器即排入权威选枪离散意图。
    /// </summary>
    internal sealed class BattleLoadoutPanelDriver : IHudDriver, IDisposable
    {
        private const string BlockerName = "LoadoutPanel";

        private static readonly Color SelectedBarColor = new Color(0f, 0.698f, 1f, 1f);        // #00B2FF 冰青蓝
        private static readonly Color UnselectedBarColor = new Color(0.169f, 0.2f, 0.251f, 0.5f); // #2B3340

        private readonly IBattleReadModel _model;
        private readonly InputService _input;
        private readonly BattleLoadoutPanelView _view;

        private bool _open;
        private bool _disposed;
        private bool _lastHintVisible;
        private int _lastHintStateKey = int.MinValue;
        private int _lastStatusStateKey = int.MinValue;
        private int _lastPrimaryId = int.MinValue;
        private int _lastSecondaryId = int.MinValue;

        public BattleLoadoutPanelDriver(IBattleReadModel model, InputService input, BattleLoadoutPanelView view)
        {
            _model = model ?? throw new ArgumentNullException(nameof(model));
            _input = input;
            _view = view;
            if (_view == null) return;

            _view.gameObject.SetActive(true);
            if (_view.BodyRoot != null) _view.BodyRoot.SetActive(false);
            if (_view.HintRoot != null) _view.HintRoot.SetActive(false);

            if (_view.CloseButton != null)
            {
                _view.CloseButton.onClick.RemoveAllListeners();
                _view.CloseButton.onClick.AddListener(ClosePanel);
            }

            BindSlotButtons(0, _view.PrimaryWeaponIds, _view.PrimaryButtons);
            BindSlotButtons(1, _view.SecondaryWeaponIds, _view.SecondaryButtons);

            _input?.RegisterBlocker(new IntentGate.BlockerKey(BlockerName, "LoadoutPanelOpen"), () => _open);
        }

        void IHudDriver.Tick(float deltaSeconds) => Tick();

        public void Tick()
        {
            if (_disposed || _view == null) return;

            bool hasFacts = _model.TryGetLocalLoadout(out BattleLoadoutFacts facts);
            bool canChange = hasFacts && facts.CanChange;

            if (!canChange)
            {
                if (_open) ClosePanel();
                SetHintVisible(false);
                return;
            }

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
            if (_view == null) return;

            if (_view.CloseButton != null) _view.CloseButton.onClick.RemoveAllListeners();
            ClearButtons(_view.PrimaryButtons);
            ClearButtons(_view.SecondaryButtons);
            if (_view.BodyRoot != null) _view.BodyRoot.SetActive(false);
            if (_view.HintRoot != null) _view.HintRoot.SetActive(false);
            _view.gameObject.SetActive(false);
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

        private void UpdateHintText(in BattleLoadoutFacts facts)
        {
            if (_view.HintText == null) return;
            int seconds = facts.RemainingFrames > 0
                ? (facts.RemainingFrames + SimConstants.TickRate - 1) / SimConstants.TickRate
                : -1;
            int key = (facts.IsWarmup ? 10000 : (facts.IsDead ? 20000 : 30000)) + seconds;
            if (key == _lastHintStateKey) return;
            _lastHintStateKey = key;

            if (facts.IsWarmup)
                _view.HintText.text = "按 [B] 更换武器 · 热身自由配装";
            else if (facts.IsDead)
                _view.HintText.text = "按 [B] 预选下命武器";
            else
                _view.HintText.text = $"按 [B] 更换武器 · 剩余 {seconds}s";
        }

        private void UpdatePanelContent(in BattleLoadoutFacts facts)
        {
            if (_view.StatusText != null)
            {
                int seconds = facts.RemainingFrames > 0
                    ? (facts.RemainingFrames + SimConstants.TickRate - 1) / SimConstants.TickRate
                    : -1;
                int key = (facts.IsWarmup ? 10000 : (facts.IsDead ? 20000 : 30000)) + seconds;
                if (key != _lastStatusStateKey)
                {
                    _lastStatusStateKey = key;
                    if (facts.IsWarmup)
                        _view.StatusText.text = "SYS // ARMORY  ·  热身自由配装";
                    else if (facts.IsDead)
                        _view.StatusText.text = "SYS // ARMORY  ·  阵亡预选（复活生效）";
                    else
                        _view.StatusText.text = $"SYS // ARMORY  ·  剩余 {seconds:00}s";
                }
            }

            if (_lastPrimaryId != facts.PrimaryWeaponId)
            {
                _lastPrimaryId = facts.PrimaryWeaponId;
                UpdateHighlights(_view.PrimaryWeaponIds, _view.PrimaryHighlights, facts.PrimaryWeaponId);
            }
            if (_lastSecondaryId != facts.SecondaryWeaponId)
            {
                _lastSecondaryId = facts.SecondaryWeaponId;
                UpdateHighlights(_view.SecondaryWeaponIds, _view.SecondaryHighlights, facts.SecondaryWeaponId);
            }
        }

        private void BindSlotButtons(int weaponSlot, int[] weaponIds, Button[] buttons)
        {
            if (weaponIds == null || buttons == null) return;
            int count = Math.Min(weaponIds.Length, buttons.Length);
            for (int i = 0; i < count; i++)
            {
                Button btn = buttons[i];
                if (btn == null) continue;
                int defId = weaponIds[i];
                btn.onClick.RemoveAllListeners();
                btn.onClick.AddListener(() => OnWeaponClicked(weaponSlot, defId));
            }
        }

        private void OnWeaponClicked(int weaponSlot, int weaponDefId)
        {
            if (_disposed) return;
            _input?.EnqueueLoadoutSelect(weaponSlot, weaponDefId);
        }

        private static void UpdateHighlights(int[] weaponIds, Image[] highlights, int selectedId)
        {
            if (weaponIds == null || highlights == null) return;
            int count = Math.Min(weaponIds.Length, highlights.Length);
            for (int i = 0; i < count; i++)
            {
                Image img = highlights[i];
                if (img == null) continue;
                img.color = weaponIds[i] == selectedId ? SelectedBarColor : UnselectedBarColor;
            }
        }

        private static void ClearButtons(Button[] buttons)
        {
            if (buttons == null) return;
            for (int i = 0; i < buttons.Length; i++)
                if (buttons[i] != null) buttons[i].onClick.RemoveAllListeners();
        }
    }
}
