using System;
using System.Threading;
using Cysharp.Threading.Tasks;
using LiteFramework.Core.Logging;
using LiteGame.HotFramework.UI.Runtime;
using DG.Tweening;
using UnityEngine;

namespace LiteGame.HotFramework.UI.Anim
{
    /// <summary>Plays one page animation for its caller. Navigation owns operation ordering.</summary>
    internal sealed class UITransitionRunner
    {
        public const float DefaultMaxDuration = 2f;

        private readonly ITransitionStrategy _strategy;
        private readonly TimeSpan _timeout;

        public UITransitionRunner(ITransitionStrategy strategy, float maxDuration)
        {
            _strategy = strategy;
            _timeout = TimeSpan.FromSeconds(maxDuration > 0f ? maxDuration : DefaultMaxDuration);
        }

        public async UniTask PlayAsync(UIForm form, bool showing, CancellationToken ct)
        {
            ct.ThrowIfCancellationRequested();
            if (_strategy == null) return;

            using var playback = CancellationTokenSource.CreateLinkedTokenSource(ct);
            try
            {
                var task = showing ? _strategy.PlayShow(form, playback.Token) : _strategy.PlayClose(form, playback.Token);
                using var timeout = task.Status.IsCompleted() ? null : playback.CancelAfterSlim(_timeout, DelayType.Realtime);
                await task.AttachExternalCancellation(playback.Token);
                if (playback.IsCancellationRequested && !ct.IsCancellationRequested)
                    Log.Warning($"页面 [{form.Id}] 转场超时", LogTag.UI);
            }
            catch (OperationCanceledException) when (ct.IsCancellationRequested) { throw; }
            catch (Exception ex)
            {
                Log.Warning(playback.IsCancellationRequested
                    ? $"页面 [{form.Id}] 转场超时"
                    : $"页面 [{form.Id}] 转场失败: {ex.Message}", LogTag.UI);
            }

            ct.ThrowIfCancellationRequested();
            if (showing && form.IsOpen) form.ResetShowVisual();
        }
    }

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
