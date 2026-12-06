using LiteGame.HotFramework.UI.Presentation;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace LiteGame.HotFramework.UI.Anim
{
    /// <summary>
    /// 声明式按钮按压动效组件：响应 PointerDown / PointerUp / PointerExit，
    /// 统一通过 <see cref="UIFx"/> 执行按压缩放反馈（可选挂载 <see cref="UIMotionPreset"/> 覆盖默认参数）。
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class UIButtonMotion : MonoBehaviour, IPointerDownHandler, IPointerUpHandler, IPointerExitHandler, IUIPresentationComponent
    {
        [SerializeField] private UIMotionPreset _pressPreset;
        [SerializeField] private RectTransform _targetRect;

        private Selectable _selectable;
        private UIFxHandle _activeHandle;
        private bool _isPressed;

        public UIMotionPreset PressPreset => _pressPreset;
        internal UIFxHandle ActiveHandle => _activeHandle;

        public void Attach(UIPresentationContext context) { }
        public void OnPageShow() { }
        public void OnPageHide()
        {
            _isPressed = false;
            StopAndReset();
        }

        public void ResetVisual()
        {
            _isPressed = false;
            StopAndReset();
        }

        public void Detach()
        {
            _isPressed = false;
            StopAndReset();
        }

        public RectTransform ResolveRectTransform() =>
            _targetRect != null ? _targetRect : transform as RectTransform;

        private void Awake()
        {
            TryGetComponent(out _selectable);
        }

        private void OnDisable()
        {
            _isPressed = false;
            StopAndReset();
        }

        private void OnDestroy()
        {
            _isPressed = false;
            StopAndReset();
        }

        public void OnPointerDown(PointerEventData eventData)
        {
            if (!IsInteractable()) return;
            _isPressed = true;
            PlayPress();
        }

        public void OnPointerUp(PointerEventData eventData)
        {
            if (!_isPressed) return;
            _isPressed = false;
            PlayRelease();
        }

        public void OnPointerExit(PointerEventData eventData)
        {
            if (!_isPressed) return;
            _isPressed = false;
            PlayRelease();
        }

        /// <summary>播放按下态动效。</summary>
        public UIFxHandle PlayPress()
        {
            StopWithoutReset();
            RectTransform rt = ResolveRectTransform();
            if (rt == null) return UIFxHandle.Empty;

            _activeHandle = _pressPreset != null
                ? UIFx.PlayPreset(_pressPreset, rt, reverse: false)
                : UIFx.PressScale(rt, pressed: true);
            return _activeHandle;
        }

        /// <summary>播放抬起复位动效。</summary>
        public UIFxHandle PlayRelease()
        {
            StopWithoutReset();
            RectTransform rt = ResolveRectTransform();
            if (rt == null) return UIFxHandle.Empty;

            _activeHandle = _pressPreset != null
                ? UIFx.PlayPreset(_pressPreset, rt, reverse: true)
                : UIFx.PressScale(rt, pressed: false);
            return _activeHandle;
        }

        /// <summary>中断动效并将缩放复位到 1.0。</summary>
        public void StopAndReset()
        {
            StopWithoutReset();
            RectTransform rt = ResolveRectTransform();
            if (rt != null) rt.localScale = Vector3.one;
        }

        private void StopWithoutReset()
        {
            if (_activeHandle == null) return;
            _activeHandle.Stop(complete: false);
            _activeHandle = null;
        }

        private bool IsInteractable() => _selectable == null || _selectable.IsInteractable();
    }
}
