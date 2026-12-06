using System;
using System.Threading;
using Cysharp.Threading.Tasks;
using LiteFramework.Core.Logging;
using LiteGame.HotFramework.UI.Runtime;
using DG.Tweening;
using UnityEngine;

namespace LiteGame.HotFramework.UI.Anim
{
    /// <summary>Page animations must stop touching the page when the token is cancelled.</summary>
    public interface ITransitionStrategy
    {
        UniTask PlayShow(UIForm form, CancellationToken ct);
        UniTask PlayClose(UIForm form, CancellationToken ct);
    }

    public sealed class InstantTransition : ITransitionStrategy
    {
        public UniTask PlayShow(UIForm form, CancellationToken ct) => UniTask.CompletedTask;
        public UniTask PlayClose(UIForm form, CancellationToken ct) => UniTask.CompletedTask;
    }

    public sealed class FadeSlideTransition : ITransitionStrategy
    {
        public UniTask PlayShow(UIForm form, CancellationToken ct)
        {
            ct.ThrowIfCancellationRequested();
            var seq = TransitionSequenceHelper.Build(form);
            if (UIFx.IsReduceMotion)
            {
                seq.Join(form.CanvasGroup.DOFade(1f, UIFxDefaults.ReduceMotionFadeDuration).From(0f));
                return TransitionSequenceHelper.WaitAsync(seq, ct);
            }

            seq.Join(form.CanvasGroup.DOFade(1f, UIFxDefaults.SlideDuration).From(0f));
            if (form.Root.transform is RectTransform rt)
                seq.Join(rt.DOAnchorPosY(UIFxDefaults.PageSlideOffset, UIFxDefaults.SlideDuration).From(true).SetEase(Ease.OutQuad));
            return TransitionSequenceHelper.WaitAsync(seq, ct);
        }

        public UniTask PlayClose(UIForm form, CancellationToken ct)
        {
            ct.ThrowIfCancellationRequested();
            var seq = TransitionSequenceHelper.Build(form);
            float duration = UIFx.IsReduceMotion ? UIFxDefaults.ReduceMotionFadeDuration : UIFxDefaults.PageFadeOutDuration;
            seq.Join(form.CanvasGroup.DOFade(0f, duration).SetEase(Ease.InQuad));
            return TransitionSequenceHelper.WaitAsync(seq, ct);
        }
    }

    /// <summary>机能风全屏主页面转场：快速水平滑入 + 淡入，退场干脆短滑出。</summary>
    public sealed class TacticalSlideTransition : ITransitionStrategy
    {
        public UniTask PlayShow(UIForm form, CancellationToken ct)
        {
            ct.ThrowIfCancellationRequested();
            var seq = TransitionSequenceHelper.Build(form);
            if (UIFx.IsReduceMotion)
            {
                seq.Join(form.CanvasGroup.DOFade(1f, UIFxDefaults.ReduceMotionFadeDuration).From(0f));
                return TransitionSequenceHelper.WaitAsync(seq, ct);
            }

            seq.Join(form.CanvasGroup.DOFade(1f, UIFxDefaults.TacticalShowFadeDuration).From(0f).SetEase(Ease.OutExpo));
            if (form.Root.transform is RectTransform rt)
                seq.Join(rt.DOAnchorPosX(UIFxDefaults.TacticalSlideOffset, UIFxDefaults.StandardDuration).From(true).SetEase(Ease.OutExpo));
            return TransitionSequenceHelper.WaitAsync(seq, ct);
        }

        public UniTask PlayClose(UIForm form, CancellationToken ct)
        {
            ct.ThrowIfCancellationRequested();
            var seq = TransitionSequenceHelper.Build(form);
            if (UIFx.IsReduceMotion)
            {
                seq.Join(form.CanvasGroup.DOFade(0f, UIFxDefaults.ReduceMotionFadeDuration).SetEase(Ease.InCubic));
                return TransitionSequenceHelper.WaitAsync(seq, ct);
            }

            seq.Join(form.CanvasGroup.DOFade(0f, UIFxDefaults.TacticalCloseFadeDuration).SetEase(Ease.InCubic));
            if (form.Root.transform is RectTransform rt)
                seq.Join(rt.DOAnchorPosX(-UIFxDefaults.TacticalCloseOffset, UIFxDefaults.TacticalCloseFadeDuration).SetRelative(true).SetEase(Ease.InCubic));
            return TransitionSequenceHelper.WaitAsync(seq, ct);
        }
    }

    /// <summary>机能风模态弹窗转场：0.94→1.0 缩放淡入，退场 1.0→0.96 干脆淡出。</summary>
    public sealed class TacticalPopTransition : ITransitionStrategy
    {
        public UniTask PlayShow(UIForm form, CancellationToken ct)
        {
            ct.ThrowIfCancellationRequested();
            var seq = TransitionSequenceHelper.Build(form);
            if (UIFx.IsReduceMotion)
            {
                seq.Join(form.CanvasGroup.DOFade(1f, UIFxDefaults.ReduceMotionFadeDuration).From(0f));
                return TransitionSequenceHelper.WaitAsync(seq, ct);
            }

            seq.Join(form.CanvasGroup.DOFade(1f, UIFxDefaults.TacticalPopShowDuration).From(0f).SetEase(Ease.OutCubic));
            if (form.Root.transform is RectTransform rt)
                seq.Join(rt.DOScale(Vector3.one, UIFxDefaults.TacticalPopShowDuration).From(Vector3.one * UIFxDefaults.TacticalPopFromScale).SetEase(Ease.OutCubic));
            return TransitionSequenceHelper.WaitAsync(seq, ct);
        }

        public UniTask PlayClose(UIForm form, CancellationToken ct)
        {
            ct.ThrowIfCancellationRequested();
            var seq = TransitionSequenceHelper.Build(form);
            if (UIFx.IsReduceMotion)
            {
                seq.Join(form.CanvasGroup.DOFade(0f, UIFxDefaults.ReduceMotionFadeDuration).SetEase(Ease.InCubic));
                return TransitionSequenceHelper.WaitAsync(seq, ct);
            }

            seq.Join(form.CanvasGroup.DOFade(0f, UIFxDefaults.TacticalPopCloseDuration).SetEase(Ease.InCubic));
            if (form.Root.transform is RectTransform rt)
                seq.Join(rt.DOScale(Vector3.one * UIFxDefaults.TacticalPopCloseScale, UIFxDefaults.TacticalPopCloseDuration).SetEase(Ease.InCubic));
            return TransitionSequenceHelper.WaitAsync(seq, ct);
        }
    }

    /// <summary>机能风自适应转场：全屏页走 <see cref="TacticalSlideTransition"/>，非全屏弹窗/模态窗走 <see cref="TacticalPopTransition"/>。</summary>
    public sealed class TacticalAdaptiveTransition : ITransitionStrategy
    {
        private readonly TacticalSlideTransition _slide = new TacticalSlideTransition();
        private readonly TacticalPopTransition _pop = new TacticalPopTransition();

        public UniTask PlayShow(UIForm form, CancellationToken ct) =>
            form != null && form.Info.FullScreen ? _slide.PlayShow(form, ct) : _pop.PlayShow(form, ct);

        public UniTask PlayClose(UIForm form, CancellationToken ct) =>
            form != null && form.Info.FullScreen ? _slide.PlayClose(form, ct) : _pop.PlayClose(form, ct);
    }

    internal static class TransitionSequenceHelper
    {
        public static Sequence Build(UIForm form)
        {
            var seq = DOTween.Sequence().SetAutoKill(true);
            bool manual = UIAnimationClock.IsBound || !Application.isPlaying;
            seq.SetUpdate(manual ? UpdateType.Manual : UpdateType.Normal, true);
            return seq.SetLink(form.Root, LinkBehaviour.KillOnDisable);
        }

        public static async UniTask WaitAsync(Sequence sequence, CancellationToken ct)
        {
            var completion = new UniTaskCompletionSource();
            sequence.OnComplete(() => completion.TrySetResult());
            sequence.OnKill(() => completion.TrySetResult());
            using var registration = ct.Register(() =>
            {
                try { sequence.Kill(false); }
                finally { completion.TrySetCanceled(ct); }
            });
            await completion.Task;
        }
    }
}
