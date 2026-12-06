using System;
using LiteGame.HotFramework.UI.Presentation;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace LiteGame.HotFramework.UI.Audio
{
    /// <summary>
    /// 声明式按钮/控件音效表现组件：挂在 Button/Toggle/Tab 上响应交互事件；
    /// 播放能力由所属 <see cref="UIPresentationHost"/> 向下注入，不依赖全局静态音频单例。
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class UIButtonAudio : MonoBehaviour, IPointerDownHandler, IPointerEnterHandler, IUIPresentationComponent
    {
        [SerializeField] private UISoundKind _clickSound = UISoundKind.Click;
        [SerializeField] private UISoundKind _hoverSound = UISoundKind.None;
        [SerializeField] private UISoundKind _disabledSound = UISoundKind.Disabled;
        [SerializeField] private UIAudioPreset _overridePreset;

        private Selectable _selectable;
        private Action<UISoundKind, UIAudioPreset> _play;

        public UISoundKind ClickSound => _clickSound;
        public UISoundKind HoverSound => _hoverSound;
        public UIAudioPreset OverridePreset => _overridePreset;

        internal void BindPlayer(Action<UISoundKind, UIAudioPreset> play) => _play = play;

        public void Attach(UIPresentationContext context) => _play = context?.PlayAudio;
        public void OnPageShow() { }
        public void OnPageHide() { }
        public void ResetVisual() { }
        public void Detach() => _play = null;

        private void Awake()
        {
            TryGetComponent(out _selectable);
        }

        public void OnPointerDown(PointerEventData eventData)
        {
            if (_play == null) return;
            bool interactable = _selectable == null || _selectable.IsInteractable();
            UISoundKind kind = interactable ? _clickSound : _disabledSound;
            if (kind != UISoundKind.None)
                _play(kind, _overridePreset);
        }

        public void OnPointerEnter(PointerEventData eventData)
        {
            if (_play == null || _hoverSound == UISoundKind.None) return;
            if (_selectable != null && !_selectable.IsInteractable()) return;
            _play(_hoverSound, _overridePreset);
        }
    }
}
