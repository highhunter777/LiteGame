using LiteGame.HotFramework.UI.Presentation;
using UnityEngine;
using UnityEngine.UI;

namespace LiteGame.HotFramework.UI.Anim
{
    /// <summary><see cref="UIMotionPlayer"/> 触发时机。</summary>
    public enum UIMotionTrigger
    {
        Manual = 0,
        OnEnable = 1,
    }

    /// <summary>
    /// 声明式 UI 动效播放组件：挂在 Prefab 节点上引用 <see cref="UIMotionPreset"/>，
    /// 统一通过 <see cref="UIFx.PlayPreset"/> 驱动动效（不直接碰 DOTween），
    /// 并由 <see cref="UIPresentationHost"/> 统一驱动显示/隐藏与视觉复位。
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class UIMotionPlayer : MonoBehaviour, IUIPresentationComponent
    {
        [SerializeField] private UIMotionPreset _preset;
        [SerializeField] private UIMotionTrigger _trigger = UIMotionTrigger.OnEnable;
        [SerializeField] private string _cueKey = string.Empty;
        [SerializeField, Min(0f)] private float _extraDelay;
        [SerializeField] private RectTransform _targetRect;
        [SerializeField] private CanvasGroup _targetCanvasGroup;
        [SerializeField] private Graphic _targetGraphic;

        private UIFxHandle _activeHandle;
        private bool _playedOnEnable;

        public UIMotionPreset Preset => _preset;
        public UIMotionTrigger Trigger => _trigger;
        public string CueKey => _cueKey;
        public float ExtraDelay => _extraDelay;
        internal UIFxHandle ActiveHandle => _activeHandle;

        public void Attach(UIPresentationContext context) { }

        public void OnPageShow()
        {
            if (_trigger == UIMotionTrigger.OnEnable && Application.isPlaying && isActiveAndEnabled && !_playedOnEnable)
            {
                _playedOnEnable = true;
                PlayShow();
            }
        }

        public void OnPageHide()
        {
            _playedOnEnable = false;
            StopAndReset();
        }

        public void ResetVisual() => StopAndReset();

        public void Detach()
        {
            _playedOnEnable = false;
            StopAndReset();
        }

        public RectTransform ResolveRectTransform() =>
            _targetRect != null ? _targetRect : transform as RectTransform;

        public CanvasGroup ResolveCanvasGroup()
        {
            if (_targetCanvasGroup != null) return _targetCanvasGroup;
            RectTransform rt = ResolveRectTransform();
            return rt != null && rt.TryGetComponent<CanvasGroup>(out var cg) ? cg : null;
        }

        public Graphic ResolveGraphic()
        {
            if (_targetGraphic != null) return _targetGraphic;
            RectTransform rt = ResolveRectTransform();
            return rt != null && rt.TryGetComponent<Graphic>(out var g) ? g : null;
        }

        private void OnEnable()
        {
            if (_trigger == UIMotionTrigger.OnEnable && Application.isPlaying)
            {
                _playedOnEnable = true;
                PlayShow();
            }
        }

        private void OnDisable()
        {
            _playedOnEnable = false;
            StopAndReset();
        }

        private void OnDestroy() => Detach();

        /// <summary>播放正向（入场）动效。</summary>
        public UIFxHandle PlayShow() => PlayInternal(reverse: false);

        /// <summary>播放反向（退场）动效。</summary>
        public UIFxHandle PlayHide() => PlayInternal(reverse: true);

        /// <summary>中断当前动效并按“完成态即基线”契约复位。</summary>
        public void StopAndReset()
        {
            if (_activeHandle == null) return;
            _activeHandle.Stop(complete: true);
            _activeHandle = null;
        }

        private UIFxHandle PlayInternal(bool reverse)
        {
            StopAndReset();
            if (_preset == null) return UIFxHandle.Empty;

            RectTransform rt = ResolveRectTransform();
            if (rt == null) return UIFxHandle.Empty;

            _activeHandle = UIFx.PlayPreset(
                _preset,
                rt,
                ResolveCanvasGroup(),
                ResolveGraphic(),
                reverse,
                _extraDelay);
            return _activeHandle;
        }
    }
}
