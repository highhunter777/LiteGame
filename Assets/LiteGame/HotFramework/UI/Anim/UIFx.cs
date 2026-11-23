using System;
using DG.Tweening;
using UnityEngine;
using UnityEngine.UI;
using LiteFramework;
using LiteFramework.Core.Clock;

namespace LiteGame.HotFramework.UI.Anim
{
    /// <summary>
    /// 动效原语句柄（《动画模块专项设计》§14 原语复位清单 + 《UI框架总设计》§6.3 复位契约）： 原语被中断时**属性必须复位**——本仓 DOTween 的 <c>OnKill</c> 不触发。
    /// </summary>
    public sealed class UIFxHandle : IDisposable
    {
        private Tween _tween;

        internal UIFxHandle(Tween tween)
        {
            _tween = tween ?? throw new ArgumentNullException(nameof(tween));
        }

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
    /// 动效原语库（动效设计方案 附 A.1 的实现件）：**全项目唯一碰 DOTween 的地方**。
    /// </summary>
    public static class UIFx
    {
        /// <summary>脉冲：透明度快速呼吸两次（图标/红点提醒）。完成态 = 原透明度。
        /// 缺省参单源＝<see cref="UIFxDefaults"/>（受控 API 同表引用）。</summary>
        public static UIFxHandle Pulse(Graphic g, float strength = UIFxDefaults.PulseStrength, float duration = UIFxDefaults.PulseDuration)
        {
            var baseAlpha = g.color.a;
            return new UIFxHandle(g.DOFade(baseAlpha * strength, duration)
                .SetLoops(2, LoopType.Yoyo)
                .SetUpdate(UpdateType.Manual, true)
                .SetLink(g.gameObject, LinkBehaviour.KillOnDisable));
        }

        /// <summary>闪烁：一次性高亮回落（白 → 原色）。完成态 = 原色——
        /// 与 <see cref="UIFxHandle"/> 的"完成态即基线"复位契约一致。</summary>
        public static UIFxHandle Flash(Graphic g, float duration = UIFxDefaults.FlashDuration)
        {
            var c = g.color;
            return new UIFxHandle(g.DOColor(c, duration)
                .From(Color.white)
                .SetUpdate(UpdateType.Manual, true)
                .SetLink(g.gameObject, LinkBehaviour.KillOnDisable));
        }

        /// <summary>位移入场：从 offset 相对位滑回原位。完成态 = 原 anchoredPosition。
        /// 起点 = 原位 + offset、终点 = 原位（显式 <c>.From(原位 + offset)</c>，"完成态即基线"可证）。</summary>
        public static UIFxHandle Slide(RectTransform rt, Vector2 offset, float duration = UIFxDefaults.SlideDuration)
        {
            Vector2 origin = rt.anchoredPosition;
            return new UIFxHandle(rt.DOAnchorPos(origin, duration)
                .From(origin + offset)
                .SetEase(Ease.OutQuad)
                .SetUpdate(UpdateType.Manual, true)
                .SetLink(rt.gameObject, LinkBehaviour.KillOnDisable));
        }

        /// <summary>数值滚动（CountUp）：format 为格式化委托（如 v => ((int)v).ToString()）。
        /// 完成态 = 目标文本（from→to 滚完）。</summary>
        public static UIFxHandle CountUp(TMPro.TMP_Text label, float from, float to, float duration, System.Func<float, string> format)
        {
            return new UIFxHandle(DOTween.To(() => from, v =>
                {
                    from = v;
                    label.text = format(v);
                }, to, duration)
                .SetEase(Ease.OutQuad)
                .SetUpdate(UpdateType.Manual, true)
                .SetLink(label.gameObject, LinkBehaviour.KillOnDisable));
        }
    }

    /// <summary>
    /// UI 动效和按压反馈的默认参数。
    /// </summary>
    public static class UIFxDefaults
    {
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
