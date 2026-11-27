using System;
using System.Collections.Generic;
using DG.Tweening;
using UnityEngine;
using UnityEngine.UI;
using LiteFramework;
using LiteFramework.Core.Clock;

namespace LiteGame.HotFramework.UI.Anim
{
    /// <summary>
    /// 动效原语句柄（《动画模块专项设计》§14 原语复位清单 + 《UI框架总设计》§6.3 复位契约）：
    /// 原语被中断时属性必须复位——本仓 DOTween 的 <c>OnKill</c> 不触发。
    /// </summary>
    public sealed class UIFxHandle : IDisposable
    {
        /// <summary>已完成的空句柄（用于 ReduceMotion 或零时长分支，避免空转分配）。</summary>
        public static readonly UIFxHandle Empty = new UIFxHandle();

        private Tween _tween;

        private UIFxHandle()
        {
            _tween = null;
        }

        internal UIFxHandle(Tween tween)
        {
            _tween = tween ?? throw new ArgumentNullException(nameof(tween));
        }

        /// <summary>底层补间是否仍在运行。</summary>
        public bool IsActive => _tween != null && _tween.IsActive() && _tween.IsPlaying();

        /// <summary>
        /// 跳到终值并结束（终值 = 基线/目标态——即"复位"，无需回放）。幂等。
        /// </summary>
        public void Complete()
        {
            if (_tween != null && _tween.IsActive()) _tween.Complete();
        }

        /// <summary>
        /// 停止。<paramref name="complete"/>=true：先 Complete 跳终值（复位）再 Kill——展示作用域收尾/页面关闭口径；
        /// false：直接 Kill 停半途（复用前由 UIForm.PrepareForShow 的页面级复位兜底）。
        /// </summary>
        public void Stop(bool complete)
        {
            if (_tween == null) return;
            if (complete) Complete();                     // 先跳终值再杀：Kill(true) 不复位
            if (_tween.IsActive()) _tween.Kill(false);
            _tween = null;
        }

        /// <summary>展示作用域收尾口径（= Stop(true)：复位离场，§4.4 临时动效随展示收口）。</summary>
        public void Dispose() => Stop(complete: true);
    }

    /// <summary>
    /// 动效原语库（动效设计方案 附 A.1 的实现件）：全项目唯一碰 DOTween 的原语入口。
    /// </summary>
    public static class UIFx
    {
        private static bool _reduceMotion;

        /// <summary>是否开启减少动效模式（开启后位移/缩放原语立即落终态）。</summary>
        public static bool IsReduceMotion => _reduceMotion;

        /// <summary>设置减少动效模式（由 SettingService 或测试装配点驱动）。</summary>
        public static void SetReduceMotion(bool enabled) => _reduceMotion = enabled;

        /// <summary>清零静态标志（Domain-Reload-Off 编辑场景）。</summary>
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        public static void ResetForEditorReload() => _reduceMotion = false;

        /// <summary>EditMode / Prefab 预览手动推进一帧（隔离 Editor 程序集对 DOTween 的直接依赖）。</summary>
        public static void ManualPreviewUpdate(float deltaSeconds)
        {
            if (deltaSeconds <= 0f) return;
            DOTween.ManualUpdate(deltaSeconds, deltaSeconds);
        }

        /// <summary>脉冲：透明度快速呼吸两次（图标/红点提醒）。完成态 = 原透明度。
        /// 缺省参单源＝<see cref="UIFxDefaults"/>（受控 API 同表引用）。</summary>
        public static UIFxHandle Pulse(Graphic g, float strength = UIFxDefaults.PulseStrength, float duration = UIFxDefaults.PulseDuration)
        {
            if (g == null || _reduceMotion || duration <= 0f) return UIFxHandle.Empty;
            var baseAlpha = g.color.a;
            return new UIFxHandle(g.DOFade(baseAlpha * strength, duration)
                .SetLoops(2, LoopType.Yoyo)
                .SetUpdate(UpdateType.Manual, true)
                .SetLink(g.gameObject, LinkBehaviour.KillOnDisable));
        }

        /// <summary>闪烁：一次性高亮回落（指定高亮色 → 原色）。完成态 = 原色——
        /// 与 <see cref="UIFxHandle"/> 的"完成态即基线"复位契约一致。</summary>
        public static UIFxHandle Flash(Graphic g, float duration = UIFxDefaults.FlashDuration)
            => Flash(g, Color.white, duration);

        /// <summary>闪烁：指定高亮色一次性回落到原色。</summary>
        public static UIFxHandle Flash(Graphic g, Color flashColor, float duration = UIFxDefaults.FlashDuration)
        {
            if (g == null || _reduceMotion || duration <= 0f) return UIFxHandle.Empty;
            var c = g.color;
            return new UIFxHandle(g.DOColor(c, duration)
                .From(flashColor)
                .SetUpdate(UpdateType.Manual, true)
                .SetLink(g.gameObject, LinkBehaviour.KillOnDisable));
        }

        /// <summary>位移入场：从 offset 相对位滑回原位。完成态 = 原 anchoredPosition。
        /// 起点 = 原位 + offset、终点 = 原位（显式 <c>.From(原位 + offset)</c>，"完成态即基线"可证）。</summary>
        public static UIFxHandle Slide(RectTransform rt, Vector2 offset, float duration = UIFxDefaults.SlideDuration)
        {
            if (rt == null || _reduceMotion || duration <= 0f) return UIFxHandle.Empty;
            Vector2 origin = rt.anchoredPosition;
            return new UIFxHandle(rt.DOAnchorPos(origin, duration)
                .From(origin + offset)
                .SetEase(Ease.OutExpo)
                .SetUpdate(UpdateType.Manual, true)
                .SetLink(rt.gameObject, LinkBehaviour.KillOnDisable));
        }

        /// <summary>按钮按压/抬起缩放反馈：pressed=true 缩到 pressedScale，pressed=false 回弹到 1.0。</summary>
        public static UIFxHandle PressScale(
            RectTransform rt,
            bool pressed,
            float pressedScale = UIFxDefaults.PressScaleFactor,
            float duration = UIFxDefaults.MicroDuration)
        {
            if (rt == null) return UIFxHandle.Empty;
            Vector3 target = pressed ? Vector3.one * pressedScale : Vector3.one;
            if (_reduceMotion || duration <= 0f)
            {
                rt.localScale = target;
                return UIFxHandle.Empty;
            }

            return new UIFxHandle(rt.DOScale(target, duration)
                .SetEase(Ease.OutQuad)
                .SetUpdate(UpdateType.Manual, true)
                .SetLink(rt.gameObject, LinkBehaviour.KillOnDisable));
        }

        /// <summary>缩放淡入弹出：从 fromScale/fromAlpha 落回原缩放与原透明度（完成态即基线）。</summary>
        public static UIFxHandle Pop(
            RectTransform rt,
            CanvasGroup cg = null,
            float fromScale = UIFxDefaults.TacticalPopFromScale,
            float duration = UIFxDefaults.FastDuration,
            float fromAlpha = 0f,
            float delay = 0f)
        {
            if (rt == null || _reduceMotion || duration <= 0f) return UIFxHandle.Empty;
            Vector3 originScale = rt.localScale;
            Sequence seq = DOTween.Sequence();
            seq.Join(rt.DOScale(originScale, duration).From(originScale * fromScale).SetEase(Ease.OutCubic));
            if (cg != null)
            {
                float originAlpha = cg.alpha;
                seq.Join(cg.DOFade(originAlpha, duration).From(fromAlpha).SetEase(Ease.OutCubic));
            }

            if (delay > 0f) seq.SetDelay(delay);
            seq.SetUpdate(UpdateType.Manual, true)
                .SetLink(rt.gameObject, LinkBehaviour.KillOnDisable);
            return new UIFxHandle(seq);
        }

        /// <summary>列表项阶梯滑入：最多前 maxItems 项按 step 间隔依次滑回原位（完成态即基线）。</summary>
        public static UIFxHandle StaggerSlide(
            IReadOnlyList<RectTransform> items,
            Vector2 offset,
            float duration = UIFxDefaults.StandardDuration,
            float step = UIFxDefaults.StaggerStep,
            int maxItems = UIFxDefaults.StaggerMaxItems)
        {
            if (items == null || items.Count == 0 || _reduceMotion || duration <= 0f) return UIFxHandle.Empty;

            int limit = Mathf.Min(items.Count, Mathf.Max(1, maxItems));
            Sequence seq = DOTween.Sequence();
            GameObject linkOwner = null;
            int added = 0;

            for (int i = 0; i < limit; i++)
            {
                RectTransform rt = items[i];
                if (rt == null) continue;
                if (linkOwner == null) linkOwner = rt.gameObject;

                float at = added * Mathf.Max(0f, step);
                Vector2 origin = rt.anchoredPosition;
                seq.Insert(at, rt.DOAnchorPos(origin, duration).From(origin + offset).SetEase(Ease.OutExpo));
                if (rt.TryGetComponent<CanvasGroup>(out var cg))
                {
                    float baseAlpha = cg.alpha;
                    seq.Insert(at, cg.DOFade(baseAlpha, duration).From(0f).SetEase(Ease.OutExpo));
                }

                added++;
            }

            if (added == 0)
            {
                seq.Kill(false);
                return UIFxHandle.Empty;
            }

            seq.SetUpdate(UpdateType.Manual, true)
                .SetLink(linkOwner, LinkBehaviour.KillOnDisable);
            return new UIFxHandle(seq);
        }

        /// <summary>数值滚动（CountUp）：format 为格式化委托（如 v => ((int)v).ToString()）。
        /// 完成态 = 目标文本（from→to 滚完）。</summary>
        public static UIFxHandle CountUp(TMPro.TMP_Text label, float from, float to, float duration, System.Func<float, string> format)
        {
            if (label == null || format == null) return UIFxHandle.Empty;
            if (_reduceMotion || duration <= 0f)
            {
                label.text = format(to);
                return UIFxHandle.Empty;
            }

            return new UIFxHandle(DOTween.To(() => from, v =>
                {
                    from = v;
                    label.text = format(v);
                }, to, duration)
                .SetEase(Ease.OutQuad)
                .SetUpdate(UpdateType.Manual, true)
                .SetLink(label.gameObject, LinkBehaviour.KillOnDisable));
        }

        /// <summary>
        /// 按 <see cref="UIMotionPreset"/> 播放声明式动效（供 <see cref="UIMotionPlayer"/> 与 <see cref="UIButtonMotion"/> 统一调用）。
        /// </summary>
        public static UIFxHandle PlayPreset(
            UIMotionPreset preset,
            RectTransform rt,
            CanvasGroup cg = null,
            Graphic graphic = null,
            bool reverse = false,
            float extraDelay = 0f)
        {
            if (preset == null || rt == null) return UIFxHandle.Empty;

            float duration = reverse ? preset.ReverseDuration : preset.Duration;
            float delay = Mathf.Max(0f, preset.Delay + extraDelay);
            Ease ease = ToDotweenEase(reverse ? preset.HideEase : preset.ShowEase);

            if (_reduceMotion || duration <= 0f)
            {
                ApplyReducedImmediate(preset, rt, cg, reverse);
                return UIFxHandle.Empty;
            }

            switch (preset.Kind)
            {
                case UIMotionKind.SlideFade:
                    return BuildSlideFadePreset(preset, rt, cg, reverse, duration, delay, ease);
                case UIMotionKind.PopFade:
                    return BuildPopFadePreset(preset, rt, cg, reverse, duration, delay, ease);
                case UIMotionKind.PressScale:
                {
                    Vector3 target = reverse ? Vector3.one : Vector3.one * preset.PressScale;
                    Tween t = rt.DOScale(target, duration)
                        .SetEase(ease)
                        .SetUpdate(UpdateType.Manual, true)
                        .SetLink(rt.gameObject, LinkBehaviour.KillOnDisable);
                    if (delay > 0f) t.SetDelay(delay);
                    return new UIFxHandle(t);
                }
                case UIMotionKind.Flash:
                {
                    if (graphic == null) return UIFxHandle.Empty;
                    Color baseColor = graphic.color;
                    Tween t = graphic.DOColor(baseColor, duration)
                        .From(preset.FlashColor)
                        .SetEase(ease)
                        .SetUpdate(UpdateType.Manual, true)
                        .SetLink(graphic.gameObject, LinkBehaviour.KillOnDisable);
                    if (delay > 0f) t.SetDelay(delay);
                    return new UIFxHandle(t);
                }
                case UIMotionKind.Pulse:
                {
                    if (graphic == null) return UIFxHandle.Empty;
                    float baseAlpha = graphic.color.a;
                    Tween t = graphic.DOFade(baseAlpha * preset.PulseStrength, duration)
                        .SetLoops(2, LoopType.Yoyo)
                        .SetEase(ease)
                        .SetUpdate(UpdateType.Manual, true)
                        .SetLink(graphic.gameObject, LinkBehaviour.KillOnDisable);
                    if (delay > 0f) t.SetDelay(delay);
                    return new UIFxHandle(t);
                }
                default:
                    return UIFxHandle.Empty;
            }
        }

        private static UIFxHandle BuildSlideFadePreset(
            UIMotionPreset preset,
            RectTransform rt,
            CanvasGroup cg,
            bool reverse,
            float duration,
            float delay,
            Ease ease)
        {
            Vector2 origin = rt.anchoredPosition;
            Sequence seq = DOTween.Sequence();
            if (!reverse)
            {
                seq.Join(rt.DOAnchorPos(origin, duration).From(origin + preset.SlideOffset).SetEase(ease));
                if (cg != null)
                {
                    float baseAlpha = cg.alpha;
                    seq.Join(cg.DOFade(baseAlpha, duration).From(preset.FromAlpha).SetEase(ease));
                }
            }
            else
            {
                seq.Join(rt.DOAnchorPos(origin + preset.ReverseSlideOffset, duration).SetEase(ease));
                if (cg != null) seq.Join(cg.DOFade(preset.FromAlpha, duration).SetEase(ease));
            }

            if (delay > 0f) seq.SetDelay(delay);
            seq.SetUpdate(UpdateType.Manual, true).SetLink(rt.gameObject, LinkBehaviour.KillOnDisable);
            return new UIFxHandle(seq);
        }

        private static UIFxHandle BuildPopFadePreset(
            UIMotionPreset preset,
            RectTransform rt,
            CanvasGroup cg,
            bool reverse,
            float duration,
            float delay,
            Ease ease)
        {
            Vector3 originScale = rt.localScale;
            Sequence seq = DOTween.Sequence();
            if (!reverse)
            {
                seq.Join(rt.DOScale(originScale, duration).From(originScale * preset.FromScale).SetEase(ease));
                if (cg != null)
                {
                    float baseAlpha = cg.alpha;
                    seq.Join(cg.DOFade(baseAlpha, duration).From(preset.FromAlpha).SetEase(ease));
                }
            }
            else
            {
                seq.Join(rt.DOScale(originScale * preset.FromScale, duration).SetEase(ease));
                if (cg != null) seq.Join(cg.DOFade(preset.FromAlpha, duration).SetEase(ease));
            }

            if (delay > 0f) seq.SetDelay(delay);
            seq.SetUpdate(UpdateType.Manual, true).SetLink(rt.gameObject, LinkBehaviour.KillOnDisable);
            return new UIFxHandle(seq);
        }

        private static void ApplyReducedImmediate(UIMotionPreset preset, RectTransform rt, CanvasGroup cg, bool reverse)
        {
            switch (preset.Kind)
            {
                case UIMotionKind.SlideFade:
                case UIMotionKind.PopFade:
                    if (reverse && cg != null) cg.alpha = preset.FromAlpha;
                    break;
                case UIMotionKind.PressScale:
                    rt.localScale = reverse ? Vector3.one : Vector3.one * preset.PressScale;
                    break;
            }
        }

        private static Ease ToDotweenEase(UIMotionEase ease) => ease switch
        {
            UIMotionEase.OutExpo => Ease.OutExpo,
            UIMotionEase.OutCubic => Ease.OutCubic,
            UIMotionEase.OutQuad => Ease.OutQuad,
            UIMotionEase.InCubic => Ease.InCubic,
            UIMotionEase.InQuad => Ease.InQuad,
            UIMotionEase.Linear => Ease.Linear,
            _ => Ease.OutExpo,
        };
    }

    /// <summary>
    /// UI 动效和按压反馈的默认参数（机能风四档时长 Token 单源）。
    /// </summary>
    public static class UIFxDefaults
    {
        /// <summary>微交互档（60–90ms）：按钮按压、瞬态反馈。</summary>
        public const float MicroDuration = 0.075f;

        /// <summary>快速档（120–160ms）：弹窗退场、Toast、击杀提示。</summary>
        public const float FastDuration = 0.14f;

        /// <summary>标准档（180–240ms）：全屏主页面转场、弹窗展开、列表阶梯入场。</summary>
        public const float StandardDuration = 0.22f;

        /// <summary>强调档（280–360ms）：结算横幅与数值滚动。</summary>
        public const float EmphasisDuration = 0.32f;

        /// <summary>减少动效模式下的极简淡入淡出时长（秒）。</summary>
        public const float ReduceMotionFadeDuration = 0.08f;

        /// <summary>战术滑入水平偏移（px）。</summary>
        public const float TacticalSlideOffset = 24f;

        /// <summary>战术滑出水平偏移（px）。</summary>
        public const float TacticalCloseOffset = 12f;

        /// <summary>战术转场入场淡入时长（秒）。</summary>
        public const float TacticalShowFadeDuration = 0.18f;

        /// <summary>战术转场退场淡出时长（秒）。</summary>
        public const float TacticalCloseFadeDuration = 0.12f;

        /// <summary>战术弹窗入场起始缩放。</summary>
        public const float TacticalPopFromScale = 0.94f;

        /// <summary>战术弹窗退场目标缩放。</summary>
        public const float TacticalPopCloseScale = 0.96f;

        /// <summary>战术弹窗入场时长（秒）。</summary>
        public const float TacticalPopShowDuration = 0.16f;

        /// <summary>战术弹窗退场时长（秒）。</summary>
        public const float TacticalPopCloseDuration = 0.11f;

        /// <summary>按钮按压默认缩放比例。</summary>
        public const float PressScaleFactor = 0.97f;

        /// <summary>列表阶梯入场单行间隔（秒）。</summary>
        public const float StaggerStep = 0.03f;

        /// <summary>列表阶梯入场上限行数。</summary>
        public const int StaggerMaxItems = 6;

        /// <summary>Pulse 强度：呼吸到原透明度的比例（0.2 = 呼吸到 20%）。</summary>
        public const float PulseStrength = 0.2f;

        /// <summary>Pulse 单程时长（秒；Yoyo 双程即两次呼吸）。</summary>
        public const float PulseDuration = 0.16f;

        /// <summary>Flash 高亮回落时长（秒）。</summary>
        public const float FlashDuration = 0.3f;

        /// <summary>Slide 入场时长（秒）。</summary>
        public const float SlideDuration = 0.25f;

        public const float PageSlideOffset = 40f;
        public const float PageFadeOutDuration = 0.2f;

        /// <summary>气泡展示时长（秒；UIBubble 与页面逻辑缺省共用）。</summary>
        public const float BubbleDuration = 1.5f;
    }

    /// <summary>
    /// UI 动效时钟适配（《动画模块专项设计》§1——"SetUpdate(true) 不等价 UIClock：必须由 UI 动效适配层明确接入项目 UIClock"）。
    /// </summary>
    public static class UIAnimationClock
    {
        private static IUIClock _clock;

        /// <summary>装配点绑定（进程唯一 UI 时钟）。</summary>
        public static void Bind(IUIClock clock) => _clock = clock;

        /// <summary>是否已绑定 UI 时钟（未绑定时动效走引擎自动更新兜底，见 FadeSlideTransition）。</summary>
        public static bool IsBound => _clock != null;

        /// <summary>清绑（Domain-Reload-Off 编辑场景 / 宿主关停）。</summary>
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        public static void ResetForEditorReload() => _clock = null;

        /// <summary>动效步进：UIClock 已含时停/变速语义（未绑定时退化为真实帧步进）。</summary>
        public static float Delta => _clock == null ? Time.unscaledDeltaTime : _clock.ScaledDelta;
    }

    /// <summary>
    /// DOTween 的 UIClock 轨驱动（Manual 轨的全局泵——随 UIClock 暂停即停、变速跟随）。
    /// </summary>
    public sealed class DotweenUIClockDriver : ITickable
    {
        private readonly IUIClock _clock;

        public string StatsName => "UIClockDriver";

        public DotweenUIClockDriver(IUIClock clock)
        {
            _clock = clock ?? throw new ArgumentNullException(nameof(clock));
        }

        public void Tick(float realDelta)
        {
            float step = _clock.ScaledDelta;
            if (step <= 0f) return;                           // UIClock 暂停：Manual 轨即停（不调用 = 不推进）

            // independent=true → 取 unscaled 参数；两条轨同源 UIClock 步进（时停不停 = 受 UIClock 支配）。
            DOTween.ManualUpdate(step, step);
        }
    }
}
