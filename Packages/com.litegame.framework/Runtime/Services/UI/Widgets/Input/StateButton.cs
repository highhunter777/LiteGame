using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using LiteFramework.Services.UI.Widgets.Core;

namespace LiteFramework.Services.UI.Widgets.Input
{
    /// <summary>
    /// 多态按钮：normal / pressed / disabled / selected 四态色彩 + 长按 + 连点保护。
    /// </summary>
    public class StateButton : UIWidget, IPointerDownHandler, IPointerUpHandler
    {
        [Header("多态色彩")]
        public Color NormalColor;
        public Color PressedColor;
        public Color DisabledColor;
        public Color SelectedColor;

        [Header("多态色彩令牌（空＝未令牌化，用上面序列化色）")]

        [Header("行为")]
        [Tooltip("长按触发时长（秒）")]
        public float LongPressSeconds = 0.6f;
        [Tooltip("连点保护间隔（秒）")]
        public float ClickCooldown = 0.15f;

        private Image _image;
        private bool _selected;
        private bool _pressed;
        private float _downTime;
        private float _lastClickTime;
        private bool _longPressFired;

        public bool Selected
        {
            get => _selected;
            set { if (_selected == value) return; _selected = value; RefreshVisual(); OnSelectedChanged?.Invoke(value); }
        }

        public event Action OnClickEvent;
        public event Action OnLongPressEvent;
        public event Action<bool> OnSelectedChanged;

        protected override void Awake()
        {
            base.Awake();
            _image = GetComponent<Image>();
            RefreshVisual();
        }

        protected override void OnInteractableChanged(bool value) => RefreshVisual();

        private void RefreshVisual()
        {
            if (_image == null) _image = GetComponent<Image>();
            if (_image == null) return;
            _image.color = !Interactable ? DisabledColor
                : _pressed ? PressedColor
                : _selected ? SelectedColor
                : NormalColor;
        }

        public void OnPointerDown(PointerEventData eventData)
        {
            if (!Interactable) return;
            _pressed = true;
            _downTime = Time.unscaledTime;
            _longPressFired = false;
            RefreshVisual();
        }

        public void OnPointerUp(PointerEventData eventData)
        {
            if (!_pressed) return;
            _pressed = false;
            RefreshVisual();
            if (_longPressFired) return;                     // 长按已消费，不算点击
            if (Time.unscaledTime - _downTime >= LongPressSeconds) return;
            TryClick();
        }

        private void TryClick()
        {
            if (!Interactable) return;
            if (Time.unscaledTime - _lastClickTime < ClickCooldown) return;   // 连点保护：静默吞
            _lastClickTime = Time.unscaledTime;
            PlayPressFx();
            OnClickEvent?.Invoke();
        }

        private void Update()
        {
            if (!_pressed || _longPressFired || !Interactable) return;
            if (Time.unscaledTime - _downTime >= LongPressSeconds)
            {
                _longPressFired = true;
                OnLongPressEvent?.Invoke();
            }
        }

        protected override void OnClick() { }                // 基类默认微动效已并入 TryClick，避免双触发

    }
}
