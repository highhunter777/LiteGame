using System;
using System.Collections.Generic;
using System.Threading;
using Cysharp.Threading.Tasks;
using LiteFramework.Adapters.Unity.Async;
using LiteFramework.Services.UI.Form;
using LiteFramework.Services.UI.Service;

namespace LiteFramework.Services.UI.Navigation
{
    /// <summary>Product navigation runs in order on Unity's main thread. Cancel requests on that thread.</summary>
    public sealed class UINavigationController
    {
        public const int DefaultQueueCapacity = 8;
        public const float DefaultOpenTimeoutSeconds = 10f;

        private readonly UIService _ui;
        private readonly LinkedList<Request> _queue = new LinkedList<Request>();
        private readonly Func<long> _nowMs;
        private int _queueCapacity;
        private bool _running;

        public UINavigationController(UIService ui, int queueCapacity = DefaultQueueCapacity,
            float openTimeoutSeconds = DefaultOpenTimeoutSeconds, Func<long> nowMs = null)
        {
            _ui = ui ?? throw new ArgumentNullException(nameof(ui));
            QueueCapacity = queueCapacity > 0 ? queueCapacity : DefaultQueueCapacity;
            OpenTimeoutSeconds = openTimeoutSeconds;
            _nowMs = nowMs ?? DefaultNowMs;
        }

        public int QueueCapacity
        {
            get => _queueCapacity;
            set => _queueCapacity = value > 0 ? value : throw new ArgumentOutOfRangeException(nameof(value));
        }

        public float OpenTimeoutSeconds { get; set; }
        public int QueuedCount => _queue.Count;
        public int Executed { get; private set; }
        public int RejectedByCapacity { get; private set; }
        public int TimedOut { get; private set; }
        public int CancelledWhileQueued { get; private set; }
        public Func<bool> BackInterceptor { get; set; }

        public UniTask<UIForm> GoAsync(int formId, IUIData data = null, CancellationToken ct = default)
            => Enqueue(Kind.Go, formId, data, ct).ContinueWith(result => result.Form);

        public UniTask<UIForm> ReplaceAsync(int formId, IUIData data = null, CancellationToken ct = default)
            => Enqueue(Kind.Replace, formId, data, ct).ContinueWith(result => result.Form);

        public UniTask<bool> BackAsync(CancellationToken ct = default)
        {
            _ui.ThrowIfDisposed();
            ct.ThrowIfCancellationRequested();
            if (BackInterceptor?.Invoke() == true) return UniTask.FromResult(true);
            return Enqueue(Kind.Back, 0, null, ct).ContinueWith(result => result.Handled);
        }

        public UniTask<bool> CloseIfOpenAsync(int formId, CancellationToken ct = default)
        {
            _ui.ThrowIfDisposed();
            ct.ThrowIfCancellationRequested();
            if (!_running && !_ui.IsOpen(formId)) return UniTask.FromResult(false);
            return Enqueue(Kind.Close, formId, null, ct).ContinueWith(result => result.Handled);
        }

        public UniTask CloseAllAsync(CancellationToken ct = default)
            => Enqueue(Kind.CloseAll, 0, null, ct).AsUniTask();

        private UniTask<Result> Enqueue(Kind kind, int formId, IUIData data, CancellationToken ct)
        {
            _ui.ThrowIfDisposed();
            ct.ThrowIfCancellationRequested();
            ExpireQueuedRequests();
            _ui.ThrowIfDisposed();
            // An explicit close may be releasing a dialog or loading mask.
            if (kind is not (Kind.Close or Kind.CloseAll) && _queue.Count >= QueueCapacity)
            {
                RejectedByCapacity++;
                throw new UIOpenException(UIOpenFailure.Rejected, formId, "导航队列已满");
            }

            var request = new Request(kind, formId, data, ct, _nowMs());
            var node = _queue.AddLast(request);
            if (ct.CanBeCanceled)
            {
                request.Registration = ct.Register(() => CancelQueued(node));
                if (node.List == null) request.Registration.Dispose();
            }
            PumpAsync().ForgetLogged("UINavigationController");
            return request.Completion.Task;
        }

        private void CancelQueued(LinkedListNode<Request> node)
        {
            if (node.List == null) return;
            _queue.Remove(node);
            CancelledWhileQueued++;
            var request = node.Value;
            request.Registration.Dispose();
            request.Completion.TrySetException(new UIOpenException(UIOpenFailure.Canceled, request.FormId, "导航已取消"));
        }

        private void ExpireQueuedRequests()
        {
            if (_queue.Count == 0 || OpenTimeoutSeconds <= 0f) return;
            long now = _nowMs();
            List<Request> expired = null;
            for (var node = _queue.First; node != null;)
            {
                var next = node.Next;
                if (IsExpired(node.Value, now))
                {
                    (expired ??= new List<Request>()).Add(node.Value);
                    _queue.Remove(node);
                }
                node = next;
            }
            if (expired == null) return;
            foreach (var request in expired) FailTimeout(request);
        }

        private bool IsExpired(Request request, long now)
            => request.Action is not (Kind.Close or Kind.CloseAll) && OpenTimeoutSeconds > 0f &&
                now - request.EnqueuedAtMs > OpenTimeoutSeconds * 1000f;

        private void FailTimeout(Request request)
        {
            TimedOut++;
            request.Registration.Dispose();
            request.Completion.TrySetException(new UIOpenException(UIOpenFailure.Timeout, request.FormId, "导航排队超时"));
        }

        private async UniTask PumpAsync()
        {
            if (_running) return;
            _running = true;
            try
            {
                while (_queue.First != null)
                {
                    var request = _queue.First.Value;
                    _queue.RemoveFirst();
                    request.Registration.Dispose();
                    if (IsExpired(request, _nowMs()))
                    {
                        FailTimeout(request);
                        continue;
                    }

                    try
                    {
                        _ui.ThrowIfDisposed();
                        request.Token.ThrowIfCancellationRequested();
                        var result = await ExecuteAsync(request);
                        request.Token.ThrowIfCancellationRequested();
                        Executed++;
                        request.Completion.TrySetResult(result);
                    }
                    catch (OperationCanceledException) when (request.Token.IsCancellationRequested)
                    {
                        request.Completion.TrySetException(new UIOpenException(UIOpenFailure.Canceled, request.FormId, "导航已取消"));
                    }
                    catch (Exception ex) { request.Completion.TrySetException(ex); }
                }
            }
            finally { _running = false; }
        }

        private async UniTask<Result> ExecuteAsync(Request request)
        {
            var token = request.Token;
            switch (request.Action)
            {
                case Kind.Back:
                    if (!_ui.TryGetBackTarget(out int target)) return default;
                    await _ui.CloseAsync(target, UIService.CloseReason.Back, token);
                    return new Result(handled: true);
                case Kind.Close:
                    if (!_ui.IsOpen(request.FormId)) return default;
                    await _ui.CloseAsync(request.FormId, UIService.CloseReason.User, token);
                    return new Result(handled: true);
                case Kind.CloseAll:
                    await _ui.CloseAllOpen();
                    return new Result(handled: true);
                case Kind.Replace:
                    if (_ui.TryGetBackTarget(out int current) && current != request.FormId)
                        await _ui.CloseAsync(current, UIService.CloseReason.Replace, token);
                    break;
            }
            token.ThrowIfCancellationRequested();
            var form = await _ui.ShowAsync(request.FormId, request.Data, token);
            return new Result(form: form);
        }

        private static long DefaultNowMs()
            => System.Diagnostics.Stopwatch.GetTimestamp() * 1000L / System.Diagnostics.Stopwatch.Frequency;

        private enum Kind { Go, Replace, Back, Close, CloseAll }

        private readonly struct Result
        {
            public readonly UIForm Form;
            public readonly bool Handled;

            public Result(UIForm form = null, bool handled = false)
            {
                Form = form;
                Handled = handled;
            }
        }

        private sealed class Request
        {
            public readonly Kind Action;
            public readonly int FormId;
            public readonly IUIData Data;
            public readonly CancellationToken Token;
            public readonly long EnqueuedAtMs;
            public readonly UniTaskCompletionSource<Result> Completion = new UniTaskCompletionSource<Result>();
            public CancellationTokenRegistration Registration;

            public Request(Kind action, int formId, IUIData data, CancellationToken token, long enqueuedAtMs)
            {
                Action = action;
                FormId = formId;
                Data = data;
                Token = token;
                EnqueuedAtMs = enqueuedAtMs;
            }
        }
    }
}
