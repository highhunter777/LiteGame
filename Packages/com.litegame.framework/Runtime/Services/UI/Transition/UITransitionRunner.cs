using System;
using System.Threading;
using Cysharp.Threading.Tasks;
using LiteFramework.Core.Logging;
using LiteFramework.Services.UI.Form;

namespace LiteFramework.Services.UI.Transition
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
}
