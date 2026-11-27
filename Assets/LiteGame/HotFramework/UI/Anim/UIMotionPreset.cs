using UnityEngine;

namespace LiteGame.HotFramework.UI.Anim
{
    /// <summary>声明式 UI 动效预设类型（仅覆盖简单高频交互；复杂编排走纯代码调用 UIFx）。</summary>
    public enum UIMotionKind
    {
        SlideFade = 0,
        PopFade = 1,
        PressScale = 2,
        Flash = 3,
        Pulse = 4,
    }

    /// <summary>机能风允许的缓动曲线（禁用 OutElastic / OutBounce 等软弹曲线）。</summary>
    public enum UIMotionEase
    {
        OutExpo = 0,
        OutCubic = 1,
        OutQuad = 2,
        InCubic = 3,
        InQuad = 4,
        Linear = 5,
    }

    /// <summary>
    /// 声明式 UI 动效参数预设（ScriptableObject）。
    /// 只存放纯数值参数，不承载业务逻辑，不引用 DOTween；由 <see cref="UIFx.PlayPreset"/> 统一解释执行。
    /// </summary>
    [CreateAssetMenu(menuName = "LiteGame/UI/Motion Preset", fileName = "Preset_UIMotion")]
    public sealed class UIMotionPreset : ScriptableObject
    {
        [Header("基础")]
        [SerializeField] private UIMotionKind _kind = UIMotionKind.SlideFade;
        [SerializeField, Min(0f)] private float _duration = UIFxDefaults.StandardDuration;
        [SerializeField, Min(0f)] private float _reverseDuration = UIFxDefaults.FastDuration;
        [SerializeField, Min(0f)] private float _delay;
        [SerializeField] private UIMotionEase _showEase = UIMotionEase.OutExpo;
        [SerializeField] private UIMotionEase _hideEase = UIMotionEase.InCubic;

        [Header("位移与透明度 (SlideFade / PopFade)")]
        [SerializeField] private Vector2 _slideOffset = new Vector2(UIFxDefaults.TacticalSlideOffset, 0f);
        [SerializeField] private Vector2 _reverseSlideOffset = new Vector2(-UIFxDefaults.TacticalCloseOffset, 0f);
        [SerializeField, Range(0f, 1f)] private float _fromAlpha;

        [Header("缩放 (PopFade / PressScale)")]
        [SerializeField, Range(0.5f, 1.5f)] private float _fromScale = UIFxDefaults.TacticalPopFromScale;
        [SerializeField, Range(0.5f, 1.2f)] private float _pressScale = UIFxDefaults.PressScaleFactor;

        [Header("着色与脉冲 (Flash / Pulse)")]
        [SerializeField] private Color _flashColor = Color.white;
        [SerializeField, Range(0f, 1f)] private float _pulseStrength = UIFxDefaults.PulseStrength;

        public UIMotionKind Kind => _kind;
        public float Duration => _duration;
        public float ReverseDuration => _reverseDuration;
        public float Delay => _delay;
        public UIMotionEase ShowEase => _showEase;
        public UIMotionEase HideEase => _hideEase;
        public Vector2 SlideOffset => _slideOffset;
        public Vector2 ReverseSlideOffset => _reverseSlideOffset;
        public float FromAlpha => _fromAlpha;
        public float FromScale => _fromScale;
        public float PressScale => _pressScale;
        public Color FlashColor => _flashColor;
        public float PulseStrength => _pulseStrength;
    }
}
