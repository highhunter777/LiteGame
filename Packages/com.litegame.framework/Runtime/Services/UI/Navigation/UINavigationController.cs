using System;
using System.Collections.Generic;
using System.Threading;
using Cysharp.Threading.Tasks;
using LiteFramework;
using LiteFramework.Core.Logging;
using LiteFramework.Core.Scope;
using LiteFramework.Services.UI.Form;
using LiteFramework.Services.UI.Service;
using LiteFramework.Adapters.Unity.Async;



namespace LiteFramework.Services.UI.Navigation
{
    /// <summary>
    /// 导航协调者（《UI框架总设计》§4.3：**单写者串行** + 队列上限 + 等待超时 + 可观测拒绝）。
    /// </summary>
    public sealed class UINavigationController
    {
        /// <summary>候选配置（§4.3，目标设备与真实包验证后调整）。</summary>
        public const int DefaultQueueCapacity = 8;
        public const float DefaultOpenTimeoutSeconds = 10f;

        private readonly UIService _ui;
        private readonly IUIOperationQueue<NavOp> _queue = new UIOperationQueue<NavOp>(DefaultQueueCapacity);
        private readonly Func<long> _nowMs;
        private bool _running;

        /// <summary>排队中操作数上限（不含正在执行的操作）。</summary>
        public int QueueCapacity
        {
            get => _queue.Capacity;
            set => _queue.Capacity = value;
        }

        /// <summary>排队等待上限（秒；≤0 = 不超时）。</summary>
        public float OpenTimeoutSeconds { get; set; }

        // ---- 诊断（§4.3"可观测"）----。
        public int QueuedCount => _queue.Count;
        public int Executed { get; private set; }
        public int RejectedByCapacity { get; private set; }
        public int TimedOut { get; private set; }
        public int CancelledWhileQueued { get; private set; }

        /// <summary>
        /// Back 前置拦截（§6.1 Back 优先级链首位——"Loading 阻断期间按操作取消规则处理返回， 不能悄悄穿透到下层"）：返回 true = 已消费本次 Back（取消当前阻断操作，不进入模态/页面关闭链）。
        /// </summary>
        public Func<bool> BackInterceptor { get; set; }

        /// <param name="ui">UI 服务装配服务（导航的执行引擎）。</param>
        /// <param name="nowMs">单调毫秒源（默认 Stopwatch；测试注入假时钟驱动等待超时判定）。</param>
        public UINavigationController(UIService ui, int queueCapacity = DefaultQueueCapacity,
            float openTimeoutSeconds = DefaultOpenTimeoutSeconds, Func<long> nowMs = null)
        {
            _ui = ui ?? throw new ArgumentNullException(nameof(ui));
            QueueCapacity = queueCapacity > 0 ? queueCapacity : DefaultQueueCapacity;
            OpenTimeoutSeconds = openTimeoutSeconds;
            _nowMs = nowMs ?? DefaultNowMs;
        }

        private static long DefaultNowMs()
            => System.Diagnostics.Stopwatch.GetTimestamp() * 1000L / System.Diagnostics.Stopwatch.Frequency;

        // ---- 导航 API ----。

        /// <summary>前往页面（串行）：已打开时幂等返回；排队等待期间超时/取消抛类型化异常。</summary>
        public UniTask<UIForm> GoAsync(int formId, IUIData data = null, CancellationToken ct = default)
        {
            var op = Enqueue(NavKind.Go, formId, data, ct);
            return WaitFormAsync(op, ct);
        }

        /// <summary>
        /// 显式替换当前记录（§6.1"ReplaceAsync 显式替换当前记录"）：关闭当前顶页（Replace 离场原因） 并打开目标页。
        /// </summary>
        public UniTask<UIForm> ReplaceAsync(int formId, IUIData data = null, CancellationToken ct = default)
        {
            var op = Enqueue(NavKind.Replace, formId, data, ct);
            return WaitFormAsync(op, ct);
        }

        /// <summary>
        /// 返回（§6.2 平台返回统一处理）：**Back 前置拦截**（Loading 阻断期取消，消费即返回 true） → 关闭最顶模态（无模态则最高非空组的栈顶）。
        /// </summary>
        public UniTask<bool> BackAsync(CancellationToken ct = default)
        {
            if (BackInterceptor != null && BackInterceptor())
                return UniTask.FromResult(true);          // 阻断期消费：不穿透到下层（§6.1）

            var op = Enqueue(NavKind.Back, 0, null, ct);
            return WaitBoolAsync(op, ct);
        }

        // ---- 排队与执行（单写者）----。

        private NavOp Enqueue(NavKind kind, int formId, IUIData data, CancellationToken ct)
        {
            // 安全调度点①：入队前清点过期排队项（可观测地尽早失败，不等出队）。
            SweepExpired();

            var op = new NavOp(kind, formId, data, _nowMs());
            if (!_queue.TryEnqueue(op))
            {
                op.Dispose();
                RejectedByCapacity++;
                throw new UIOpenException(UIOpenFailure.Rejected, formId,
                    $"导航队列已满（{QueueCapacity}）——拒绝排队（§4.3 队列满在创建/入栈/OnShow 之前拒绝）");
            }

            if (ct.CanBeCanceled)
            {
                op.Registration = ct.Register(() => Abandon(op));
                if (op.Finished) op.Registration.Dispose();
            }

            Log.Info($"[Nav] 入队 {kind} id={formId} 排队深度={_queue.Count} 执行中={_running}", LogTag.UI);
            PumpAsync().ForgetLogged("UINavigationController");
            return op;
        }

        /// <summary>排队期取消：标记放弃（出队时跳过——不执行、不加载）+ 等待者收类型化取消。
        /// 只故障该操作种类的完成源——另一完成源无人等待，故障它会成为 UniTask 未观察异常发布。</summary>
        private void Abandon(NavOp op)
        {
            if (op.Finished) return;
            if (!op.Started) CancelledWhileQueued++;
            op.Abandoned = true;
            try { op.Scope.Cancel(); }
            finally
            {
                try
                {
                    op.Fail(new UIOpenException(UIOpenFailure.Canceled, op.FormId,
                    op.Kind == NavKind.Back ? "导航 Back 被取消" : $"导航 {op.Kind}[{op.FormId}] 被取消"));
                }
                finally { op.Dispose(); }
            }
        }

        private async UniTask PumpAsync()
        {
            if (_running) return;                          // 单写者：已在跑的操作链继续消费队列
            _running = true;
            try
            {
                while (_queue.TryDequeue(out NavOp op))
                {
                    if (op.Abandoned) { op.Dispose(); continue; }

                    // 安全调度点②：出队判等待超时（排队期被取消的项由 Abandon 标记跳过）。
                    if (IsExpired(op))
                    {
                        FailTimeout(op);
                        continue;
                    }

                    op.Started = true;
                    op.Scope.MarkRunning();
                    try
                    {
                        await ExecuteAsync(op);
                        Executed++;
                    }
                    catch (Exception ex)
                    {
                        op.Fail(ex);
                    }
                    finally
                    {
                        op.Dispose();
                    }
                }
            }
            finally
            {
                _running = false;
            }
        }

        /// <summary>单条导航操作执行（Go/Back/Replace）：成功即标记终态；异常由 Pump 统一转 Fail。</summary>
        private async UniTask ExecuteAsync(NavOp op)
        {
            if (op.Kind == NavKind.Back)
            {
                bool hasTarget = _ui.TryGetBackTarget(out int target);
                if (hasTarget) await _ui.CloseAsync(target, UIService.CloseReason.Back);
                op.Succeed(hasTarget);
                return;
            }
            if (op.Kind == NavKind.Replace && _ui.TryGetBackTarget(out int current) && current != op.FormId)
                await _ui.CloseAsync(current, UIService.CloseReason.Replace);
            var form = await _ui.ShowAsync(op.FormId, op.Data, op.Scope.Token);
            op.Succeed(form);
        }

        /// <summary>清点排队项的等待超时（入队/出队两个调度点共用）。</summary>
        private void SweepExpired()
        {
            if (OpenTimeoutSeconds <= 0f) return;
            if (_queue.Count == 0) return;

            var keep = new List<NavOp>(_queue.Count);
            long limitMs = (long)(OpenTimeoutSeconds * 1000f);
            while (_queue.TryDequeue(out NavOp op))
            {
                if (!op.Abandoned && (_nowMs() - op.EnqueuedAtMs) > limitMs)
                {
                    FailTimeout(op);
                    continue;
                }
                keep.Add(op);
            }
            foreach (var op in keep) _queue.TryEnqueue(op);
        }

        private void FailTimeout(NavOp op)
        {
            TimedOut++;
            try { op.Scope.Cancel(); }
            catch (Exception error) { Log.Error(error, "navigation timeout cancellation failed", LogTag.UI); }
            finally
            {
                try
                {
                    op.Fail(new UIOpenException(UIOpenFailure.Timeout, op.FormId,
                    op.Kind == NavKind.Back
                        ? $"导航 Back 排队等待超时（{OpenTimeoutSeconds}s）"
                        : $"导航 {op.Kind}[{op.FormId}] 排队等待超时（{OpenTimeoutSeconds}s）——队列被长操作阻塞"));
                }
                finally { op.Dispose(); }
            }
        }

        private bool IsExpired(NavOp op)
            => OpenTimeoutSeconds > 0f && (_nowMs() - op.EnqueuedAtMs) > (long)(OpenTimeoutSeconds * 1000f);

        // ---- 等待侧 ----。

        // 取消登记属于操作，等待者退出不释放它；否则取消回调可能在执行前被注销。
        private static UniTask<UIForm> WaitFormAsync(NavOp op, CancellationToken ct)
            => op.FormCompletion.Task.AttachExternalCancellation(ct);

        private static UniTask<bool> WaitBoolAsync(NavOp op, CancellationToken ct)
            => op.BoolCompletion.Task.AttachExternalCancellation(ct);

        private enum NavKind { Go, Replace, Back }

        private sealed class NavOp
        {
            public readonly NavKind Kind;
            public readonly int FormId;
            public readonly IUIData Data;
            public readonly long EnqueuedAtMs;
            public readonly OperationScope Scope;          // 操作作用域（取消/合并键/状态）
            public readonly UniTaskCompletionSource<UIForm> FormCompletion = new UniTaskCompletionSource<UIForm>();
            public readonly UniTaskCompletionSource<bool> BoolCompletion = new UniTaskCompletionSource<bool>();
            public CancellationTokenRegistration Registration;
            public bool Started;
            public bool Abandoned;
            public bool Finished { get; private set; }
            private bool _disposed;

            public NavOp(NavKind kind, int formId, IUIData data, long enqueuedAtMs)
            {
                Kind = kind;
                FormId = formId;
                Data = data;
                EnqueuedAtMs = enqueuedAtMs;
                Scope = OperationScope.Start("ui.nav", kind + ":" + formId);
            }

            public void Dispose()
            {
                if (_disposed) return;
                _disposed = true;
                Finished = true;
                try { Registration.Dispose(); }
                finally { Scope.Dispose(); }
            }

            public void Succeed(UIForm form)
            {
                if (Finished) return;
                Finished = true;
                Scope.MarkSucceeded();
                FormCompletion.TrySetResult(form);
            }

            public void Succeed(bool result)
            {
                if (Finished) return;
                Finished = true;
                Scope.MarkSucceeded();
                BoolCompletion.TrySetResult(result);
            }

            /// <summary>只故障本种类的完成源（Back 走 Bool 源；Go/Replace 走 Form 源——
            /// 另一源无人等待，故障它会成为 UniTask 未观察异常）。</summary>
            public void Fail(Exception ex)
            {
                if (Finished) return;
                Finished = true;
                Scope.MarkFailed();
                if (Kind == NavKind.Back) BoolCompletion.TrySetException(ex);
                else FormCompletion.TrySetException(ex);
            }
        }
    }
}
