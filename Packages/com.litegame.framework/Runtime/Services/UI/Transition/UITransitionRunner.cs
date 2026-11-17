using System;
using System.Collections.Generic;
using Cysharp.Threading.Tasks;
using LiteFramework.Adapters.Unity.Async;
using LiteFramework.Core.Diagnostics;
using LiteFramework.Core.Logging;
using LiteFramework.Services.UI.Anim;
using LiteFramework.Services.UI.Form;
using LiteFramework.Services.UI.Navigation;

namespace LiteFramework.Services.UI.Transition
{
    /// <summary>帧末启动转场；串行处理当前事务、一个待办与超时，并统一恢复输入。</summary>
    public sealed class UITransitionRunner : IModuleStats
    {
        public const float DefaultMaxDuration = 2f;

        private readonly ITransitionStrategy _strategy;
        private readonly IReplaceTransition _replace;
        private readonly float _maxDuration;
        private readonly IUIOperationQueue<TransitionContext> _queued = new UIOperationQueue<TransitionContext>(1);
        private TransitionContext _current;
        private float _phaseTime;

        public event Action<TransitionContext> Began;
        public event Action<TransitionOutcome> Finished;

        public UITransitionRunner(ITransitionStrategy strategy,
            IReplaceTransition replaceTransition = null,
            float maxDuration = DefaultMaxDuration, string name = "UITransition")
        {
            _strategy = strategy ?? throw new ArgumentNullException(nameof(strategy));
            _replace = replaceTransition;
            _maxDuration = maxDuration > 0f ? maxDuration : DefaultMaxDuration;
        }

        public TransitionId Phase { get; private set; }
        public bool Busy => _current != null;
        public int QueueLength => _queued.Count;
        public int DroppedCount => _queued.RejectedCount;
        public long TotalTransitions { get; private set; }

        public bool IsLocked(UIForm form)
            => _current != null && (ReferenceEquals(_current.Outgoing, form) || ReferenceEquals(_current.Incoming, form));

        public UniTask<TransitionOutcome> PlayAsync(TransitionMode mode, UIForm outgoing, UIForm incoming)
        {
            var operation = new TransitionContext(mode, outgoing, incoming, _maxDuration);
            if (_current == null)
                Accept(operation);
            else if (incoming != null && ReferenceEquals(incoming, _current.Incoming))
                Skip(operation);
            else if (!_queued.TryEnqueue(operation))
            {
                Log.Warning($"转场队列已满——请求丢弃(mode={mode}，累计 {DroppedCount})", LogTag.UI);
                Skip(operation);
            }
            return operation.Completion.Task;
        }

        /// <summary>表现只在帧末启动；即使同步完成，也留到下一次 Tick 收尾。</summary>
        public void Tick(float realDelta)
        {
            var operation = _current;
            if (operation != null)
            {
                if (Phase == TransitionId.Idle)
                {
                    SetPhase(operation.Mode == TransitionMode.Pop ? TransitionId.Out : TransitionId.In);
                    SetInput(operation.Outgoing, false);
                    SetInput(operation.Incoming, false);
                    if (IsGone(operation.Outgoing) || IsGone(operation.Incoming))
                        operation.Result = TransitionResultKind.Cancelled;
                    else
                        PlayAsync(operation).ForgetLogged("UITransition");
                }
                else
                {
                    if (!operation.Result.HasValue && (IsGone(operation.Outgoing) || IsGone(operation.Incoming)))
                        operation.Result = TransitionResultKind.Cancelled;
                    if (!operation.Result.HasValue && _phaseTime > operation.MaxDuration)
                    {
                        Log.Error($"转场超时({operation.MaxDuration:0.##}s)——取消策略工作并强制收尾(mode={operation.Mode})", LogTag.UI);
                        operation.Result = TransitionResultKind.TimedOut;
                    }
                    if (operation.Result.HasValue)
                    {
                        if (operation.Result is TransitionResultKind.Cancelled or TransitionResultKind.TimedOut)
                            operation.Scope.Cancel();
                        SetPhase(TransitionId.Idle);
                        Complete(operation);
                    }
                    else
                        _phaseTime += realDelta;
                }
            }
            else
                _phaseTime += realDelta;

            if (_current == null && _queued.TryDequeue(out TransitionContext next))
                Accept(next);
        }

        private void Accept(TransitionContext operation)
        {
            _current = operation;
            operation.Scope.MarkRunning();
            Began?.Invoke(operation);
        }

        private static void Skip(TransitionContext operation)
        {
            operation.Result = TransitionResultKind.Skipped;
            operation.Scope.Cancel();
            operation.Scope.Dispose();
            operation.Completion.TrySetResult(Outcome(operation));
        }

        private async UniTask PlayAsync(TransitionContext operation)
        {
            try
            {
                switch (operation.Mode)
                {
                    case TransitionMode.Pop:
                        await _strategy.PlayClose(operation.Outgoing, operation.Playback);
                        break;
                    case TransitionMode.Push:
                        await _strategy.PlayShow(operation.Incoming, operation.Playback);
                        break;
                    case TransitionMode.Replace:
                        if (_replace != null)
                            await _replace.PlayReplace(operation.Outgoing, operation.Incoming, operation.Playback);
                        else
                            await UniTask.WhenAll(_strategy.PlayClose(operation.Outgoing, operation.Playback),
                                _strategy.PlayShow(operation.Incoming, operation.Playback));
                        break;
                }
                operation.Result ??= operation.Playback.Finished ? operation.Playback.Outcome switch
                {
                    MotionOutcome.Cancelled => TransitionResultKind.Cancelled,
                    MotionOutcome.Failed => TransitionResultKind.Failed,
                    _ => TransitionResultKind.Completed,
                } : TransitionResultKind.Completed;
            }
            catch (OperationCanceledException)
            {
                operation.Result ??= TransitionResultKind.Cancelled;
            }
            catch (Exception ex)
            {
                Log.Error($"转场表现失败(mode={operation.Mode}):{ex.Message}", LogTag.UI);
                operation.Result ??= TransitionResultKind.Failed;
            }
        }

        private void Complete(TransitionContext operation)
        {
            _current = null;
            RestoreInput(operation.Outgoing);
            RestoreInput(operation.Incoming);
            var outcome = Outcome(operation);
            if (outcome.Kind == TransitionResultKind.Completed) operation.Scope.MarkSucceeded();
            else if (outcome.Kind == TransitionResultKind.Failed) operation.Scope.MarkFailed();
            else operation.Scope.Cancel();
            operation.Scope.Dispose();
            operation.Completion.TrySetResult(outcome);
            Finished?.Invoke(outcome);
        }

        private void SetPhase(TransitionId phase)
        {
            Phase = phase;
            _phaseTime = 0f;
            TotalTransitions++;
        }

        private static bool IsGone(UIForm form)
            => form != null && (form.State is UIFormState.Recycled or UIFormState.Disposed);

        private static void SetInput(UIForm form, bool interactable)
        {
            if (form?.CanvasGroup != null) form.CanvasGroup.interactable = interactable;
        }

        private static void RestoreInput(UIForm form)
        {
            if (form != null)
                SetInput(form, !(form.State is UIFormState.Paused or UIFormState.Closing or UIFormState.Recycled or UIFormState.Disposed));
        }

        private static TransitionOutcome Outcome(TransitionContext operation)
        {
            var kind = operation.Result ?? TransitionResultKind.Cancelled;
            return new TransitionOutcome
            {
                Mode = operation.Mode,
                Outgoing = operation.Outgoing,
                Incoming = operation.Incoming,
                Kind = kind,
                Completed = kind == TransitionResultKind.Completed,
                TimedOut = kind == TransitionResultKind.TimedOut,
            };
        }

        public string StatsName => "UITransition";

        public void Snapshot(Dictionary<string, string> into)
        {
            into.Clear();
            into["阶段"] = Phase.ToString();
            into["阶段时长"] = _phaseTime.ToString("0.0");
            into["忙"] = Busy ? "是" : "否";
            into["队列"] = QueueLength.ToString();
            into["丢弃"] = DroppedCount.ToString();
            into["累计"] = TotalTransitions.ToString();
        }
    }
}
