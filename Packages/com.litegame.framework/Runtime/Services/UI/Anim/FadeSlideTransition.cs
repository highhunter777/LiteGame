using System.Threading;
using Cysharp.Threading.Tasks;
using DG.Tweening;
using LiteFramework.Services.UI.Form;
using LiteFramework.Services.UI.Transition;
using UnityEngine;

namespace LiteFramework.Services.UI.Anim
{
    public sealed class FadeSlideTransition : ITransitionStrategy
    {
        public UniTask PlayShow(UIForm form, CancellationToken ct)
        {
            ct.ThrowIfCancellationRequested();
            var seq = BuildSequence(form);
            seq.Join(form.CanvasGroup.DOFade(1f, UIFxDefaults.SlideDuration).From(0f));
            if (form.Root.transform is RectTransform rt)
                seq.Join(rt.DOAnchorPosY(UIFxDefaults.PageSlideOffset, UIFxDefaults.SlideDuration).From(true).SetEase(Ease.OutQuad));
            return WaitAsync(seq, ct);
        }

        public UniTask PlayClose(UIForm form, CancellationToken ct)
        {
            ct.ThrowIfCancellationRequested();
            var seq = BuildSequence(form);
            seq.Join(form.CanvasGroup.DOFade(0f, UIFxDefaults.PageFadeOutDuration).SetEase(Ease.InQuad));
            return WaitAsync(seq, ct);
        }

        private static Sequence BuildSequence(UIForm form)
        {
            var seq = DOTween.Sequence().SetAutoKill(true);
            bool manual = UIAnimationClock.IsBound || !Application.isPlaying;
            seq.SetUpdate(manual ? UpdateType.Manual : UpdateType.Normal, true);
            return seq.SetLink(form.Root, LinkBehaviour.KillOnDisable);
        }

        private static async UniTask WaitAsync(Sequence sequence, CancellationToken ct)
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
