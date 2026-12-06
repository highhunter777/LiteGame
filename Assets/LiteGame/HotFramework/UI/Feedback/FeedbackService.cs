using System;
using System.Threading;
using Cysharp.Threading.Tasks;
using LiteFramework.Adapters.Unity;
using LiteFramework.Core.Clock;
using LiteFramework.Core.Logging;
using LiteGame.HotFramework.UI.Anim;
using LiteGame.HotFramework.UI.Runtime;
using LiteGame.HotFramework.UI.Widgets;

namespace LiteGame.HotFramework.UI.Feedback
{
    /// <summary>反馈页面身份与缺省文案；由应用装配显式提供。</summary>
    public sealed class FeedbackOptions
    {
        public FeedbackOptions(int errorFormId, int confirmFormId, int loadingFormId, int toastFormId,
            string loadingMessage, string retryText, string confirmText, string exitText)
        {
            ErrorFormId = errorFormId;
            ConfirmFormId = confirmFormId;
            LoadingFormId = loadingFormId;
            ToastFormId = toastFormId;
            LoadingMessage = loadingMessage ?? throw new ArgumentNullException(nameof(loadingMessage));
            RetryText = retryText ?? throw new ArgumentNullException(nameof(retryText));
            ConfirmText = confirmText ?? throw new ArgumentNullException(nameof(confirmText));
            ExitText = exitText ?? throw new ArgumentNullException(nameof(exitText));
        }

        public int ErrorFormId { get; }
        public int ConfirmFormId { get; }
        public int LoadingFormId { get; }
        public int ToastFormId { get; }
        public string LoadingMessage { get; }
        public string RetryText { get; }
        public string ConfirmText { get; }
        public string ExitText { get; }
    }

    /// <summary>
    /// 统一 UI 反馈服务：内聚串行弹窗（错误/确认）、嵌套加载遮罩与多条并存 Toast（含 UIClock 计时步进）。
    /// </summary>
    public sealed class FeedbackService : IConfirmDialog, ITickable, IDisposable
    {
        /// <summary>Toast 默认时长（秒）。</summary>
        public const float DefaultToastSeconds = 2f;

        private readonly UIService _ui;
        private readonly FeedbackOptions _options;
        private readonly int _errorFormId;
        private readonly int _confirmFormId;
        private readonly int _loadingFormId;
        private readonly int _toastFormId;

        private readonly Func<int, UniTask<UIForm>> _open;
        private readonly Func<int, UniTask> _close;
        private readonly Func<int, bool> _isOpen;

        private readonly SemaphoreSlim _dialogGate = new SemaphoreSlim(1, 1);
        private UIDialog _currentDialog;
        private int _currentDialogFormId;
        private bool _dialogSettledExternally;

        private int _loadingDepth;
        private int _loadingEpoch;
        private CancellationTokenSource _loadingCts;
        private UIForm _loadingForm;
        private string _loadingMessage;
        private float? _loadingProgress;
        private UIForm _toastForm;
        private Toast _toast;
        private bool _disposed;

        public FeedbackService(UIService ui,
            FeedbackOptions options,
            Func<int, UniTask<UIForm>> open = null,
            Func<int, UniTask> close = null,
            Func<int, bool> isOpen = null)
        {
            _ui = ui ?? throw new ArgumentNullException(nameof(ui));
            _options = options ?? throw new ArgumentNullException(nameof(options));
            _errorFormId = options.ErrorFormId;
            _confirmFormId = options.ConfirmFormId;
            _loadingFormId = options.LoadingFormId;
            _toastFormId = options.ToastFormId;
            _loadingMessage = options.LoadingMessage;
            _open = open ?? (id => _ui.GoAsync(id));
            _close = close ?? CloseThroughUiAsync;
            _isOpen = isOpen ?? _ui.IsOpen;

            _ui.FormClosed += OnFormClosed;
            _ui.AddBackInterceptor(TryCancelLoading, prepend: true);
        }

        // ---- Loading ----。

        /// <summary>是否处于加载阻断（嵌套 &gt; 0）。</summary>
        public bool IsLoading => _loadingDepth > 0;

        /// <summary>阻断期取消源（长操作绑定它——Back 取消即取消操作本体）。</summary>
        public CancellationToken LoadingToken => _loadingCts?.Token ?? CancellationToken.None;

        /// <summary>
        /// 开始一段加载阻断（嵌套安全：计数 &gt; 0 即阻断，最后一个结束才解除）。
        /// </summary>
        public LoadingScope BeginLoading(string message = null)
        {
            if (_disposed) throw new ObjectDisposedException(nameof(FeedbackService));
            if (_loadingDepth == 0)
            {
                _loadingCts = new CancellationTokenSource();
                _loadingMessage = string.IsNullOrEmpty(message) ? _options.LoadingMessage : message;   // 写全量复位（不留上次残留）
                _loadingProgress = null;                                                  // 开场默认不定态
                _loadingEpoch++;                                                          // 新代：本段开面以此认领
                OpenLoadingAsync(_loadingMessage, _loadingEpoch).ForgetLogged("FeedbackService");
            }
            _loadingDepth++;
            return new LoadingScope(this);
        }

        private async UniTask OpenLoadingAsync(string message, int epoch)
        {
            try
            {
                UIForm form = await _open(_loadingFormId);
                if (epoch != _loadingEpoch)
                {
                    // 本段阻断已在开面落地前结束（快路径进房：Begin→End 快于异步入队的开面）： - 新段已在场且尚无认领面 → 本面转给当前段（同一表单实例——收养，不留孤儿）； - 无新段且无认领面 → 落地即收（不留永久阻断）； - 已有认领面 → 不动（可能就是同一实例。）。
                    if (_loadingDepth > 0 && _loadingForm == null)
                    {
                        _loadingForm = form;
                        ApplyLoadingState(form);
                    }
                    else if (_loadingForm == null)
                    {
                        await CloseFormAsync(form);
                    }
                    return;
                }
                _loadingForm = form;
                ApplyLoadingState(form);
            }
            catch (OperationCanceledException) { /* 遮罩打开被取消（Shutdown/Close）——静默 */ }
            catch (Exception ex)
            {
                // 反馈面失败不该吞掉被门控操作——只落日志（§6.1"请求失败的反馈可观察"）。
                Log.Error($"加载遮罩打开失败[{_loadingFormId}]:{ex.Message}", LogTag.UI);
            }
        }

        /// <summary>把当前文案/进度/阻断态写到遮罩（开面落地、旧代面转认领两路共用）。</summary>
        private void ApplyLoadingState(UIForm form)
        {
            var mask = form.Root.GetComponentInChildren<LoadingMask>(true);
            if (mask == null)
            {
                Log.Error($"加载遮罩表单[{_loadingFormId}] 缺少 LoadingMask 组件——表单装配错误", LogTag.UI);
                return;
            }
            mask.RandomizeBackdrop();
            mask.SetStatus(_loadingMessage, _loadingProgress);   // 首写不丢：开面完成写缓存全量
            mask.SetBlocking(true);
        }

        /// <summary>当前加载文案（工作台/诊断回读——缓存值，非活动期回落默认文案）。</summary>
        public string CurrentLoadingMessage => _loadingMessage ?? string.Empty;

        /// <summary>
        /// 推送加载状态（<see cref="LoadingScope.Report"/>——主线程推送式，服务不建每帧泵）。
        /// </summary>
        public void ReportLoading(string message, float? progress01)
        {
            _loadingMessage = string.IsNullOrEmpty(message) ? _options.LoadingMessage : message;
            _loadingProgress = progress01;
            if (_loadingForm == null) return;
            _loadingForm.Root.GetComponentInChildren<LoadingMask>(true)
                ?.SetStatus(_loadingMessage, _loadingProgress);
        }

        /// <summary>Back 拦截（导航链首位）：阻断中取消当前操作并消费本次返回；未阻断 = 不消费。</summary>
        public bool TryCancelLoading()
        {
            if (!IsLoading) return false;
            _loadingCts?.Cancel();                        // 取消信号给被门控操作（不强行结束——它自行收尾）
            return true;                                  // 消费本次 Back：不穿透到下层页面
        }

        private void EndLoading()
        {
            if (_disposed) return;
            _loadingDepth--;
            if (_loadingDepth <= 0)
            {
                _loadingDepth = 0;
                _loadingEpoch++;                  // 收场换代：在途开面落地时——新段已在场则转认领，否则自收
                _loadingMessage = _options.LoadingMessage;      // 复位（下次开面写全量）
                _loadingProgress = null;
                _loadingCts?.Dispose();
                _loadingCts = null;
                CloseLoadingAsync().ForgetLogged("FeedbackService");
            }
        }

        private async UniTask CloseThroughUiAsync(int id)
        {
            await _ui.CloseIfOpenAsync(id);
        }

        private async UniTask CloseLoadingAsync()
        {
            UIForm form = _loadingForm;
            _loadingForm = null;
            await CloseFormAsync(form);
        }

        /// <summary>收一张面（null/未开 = 安全幂等）——正常收口与**在途孤儿面**落地自收共用。</summary>
        private async UniTask CloseFormAsync(UIForm form)
        {
            if (form == null || !_isOpen(form.Id)) return;
            try { await _close(form.Id); }
            catch (Exception ex) { Log.Error($"加载遮罩关闭失败:{ex.Message}", LogTag.UI); }
        }

        // ---- 错误/重试 ----。

        /// <summary>错误弹窗表单 id（装配面读——模态登记等消费单源取值，不另写数字）。</summary>
        public int ErrorFormId => _errorFormId;

        /// <summary>加载面表单 id（只读口——与 <see cref="ErrorFormId"/>/<see cref="ConfirmFormId"/> 同款单源）。</summary>
        public int LoadingFormId => _loadingFormId;

        /// <summary>加载面**已真正打开**（区别于 <see cref="IsLoading"/>＝作用域在场：Begin 的开面是异步
        /// 入队（转场/prefab 加载），"作用域已真、面尚在途"时若走到 End，排队中的开面随后落地会**无人收**
        /// （遮罩永久阻断）——消费方要"等面开再压重活"时读本口。</summary>
        public bool LoadingVisible => _loadingForm != null && _isOpen(_loadingForm.Id);

        /// <summary>确认弹窗表单 id（同上——单源取值口）。</summary>
        public int ConfirmFormId => _confirmFormId;

        public bool TryGetActiveDialog(out UIDialog dialog)
        {
            dialog = _currentDialog;
            return dialog != null;
        }

        /// <summary>
        /// 错误弹窗（统一失败反馈）：可重试 = Ok("重试")/Cancel("退出") 双按钮；否则单按钮确认。
        /// </summary>
        public UniTask<bool> ShowErrorAsync(string title, string message, bool retryable,
            string mergeKey = null, CancellationToken ct = default)
        {
            return ShowDialogAsync(
                _errorFormId,
                title,
                message,
                okText: retryable ? _options.RetryText : _options.ConfirmText,
                cancelText: retryable ? _options.ExitText : null,
                ct);
        }

        /// <summary>
        /// 确认弹窗（双按钮：Ok＝确认 / Cancel＝取消；被外部关闭＝false）。
        /// </summary>
        public UniTask<bool> ConfirmAsync(string title, string message,
            string okText = null, string cancelText = null, string mergeKey = null, CancellationToken ct = default)
        {
            return ShowDialogAsync(
                _confirmFormId,
                title,
                message,
                okText: okText ?? _options.ConfirmText,
                cancelText: cancelText,
                ct);
        }

        UniTask<bool> IConfirmDialog.ShowAsync(string title, string message, string okText, string cancelText)
            => ConfirmAsync(title, message, okText, cancelText);

        private async UniTask<bool> ShowDialogAsync(int formId, string title, string message,
            string okText, string cancelText, CancellationToken ct)
        {
            if (_disposed) throw new ObjectDisposedException(nameof(FeedbackService));

            await _dialogGate.WaitAsync(ct);
            try
            {
                if (_disposed) return false;
                ct.ThrowIfCancellationRequested();

                UIForm form = await _open(formId);
                UIDialog dialog = form?.Root != null ? form.Root.GetComponentInChildren<UIDialog>(true) : null;
                if (dialog == null)
                {
                    Log.Error($"弹窗表单[{formId}] 缺少 UIDialog 组件", LogTag.UI);
                    if (_isOpen(formId)) await _close(formId);
                    return false;
                }

                _currentDialog = dialog;
                _currentDialogFormId = formId;
                _dialogSettledExternally = false;

                using CancellationTokenRegistration reg = ct.Register(() => dialog.SettleExternally());
                bool ok = await dialog.WaitAsync(
                    title ?? string.Empty,
                    message ?? string.Empty,
                    okText ?? _options.ConfirmText,
                    cancelText);

                _currentDialog = null;
                _currentDialogFormId = 0;
                if (_isOpen(formId)) await _close(formId);
                return ok && !_dialogSettledExternally;
            }
            finally
            {
                if (!_disposed) _dialogGate.Release();
            }
        }

        private void OnFormClosed(int formId)
        {
            if (formId != 0 && formId == _currentDialogFormId)
            {
                _dialogSettledExternally = true;
                _currentDialog?.SettleExternally();
            }
        }

        // ---- Toast ----。

        /// <summary>非阻断短提示（**多条并存**：新提示不替换旧提示，各自计时独立消失）。</summary>
        public void ShowToast(string message, float seconds = DefaultToastSeconds)
        {
            if (_disposed) throw new ObjectDisposedException(nameof(FeedbackService));
            PushToastAsync(message, seconds).ForgetLogged("FeedbackService");
        }

        private async UniTask PushToastAsync(string message, float seconds)
        {
            try
            {
                if (_toast == null || !_isOpen(_toastFormId))
                {
                    UIForm form = await _open(_toastFormId);
                    if (_disposed) return;
                    _toastForm = form;
                    _toast = form.Root.GetComponentInChildren<Toast>(true);
                    if (_toast == null)
                    {
                        Log.Error($"Toast 表单[{_toastFormId}] 缺少 Toast 组件——表单装配错误", LogTag.UI);
                        return;
                    }
                }
                _toast.Show(message, seconds);
            }
            catch (OperationCanceledException) { /* Toast 打开被取消——静默 */ }
            catch (Exception ex) { Log.Error($"Toast 打开失败[{_toastFormId}]:{ex.Message}", LogTag.UI); }
        }

        /// <summary>当前首个可见 Toast 文本（诊断/测试面；未显示 = ""）。多条并存下取最早一条。</summary>
        public string CurrentToast => _toast != null ? _toast.FirstVisibleText : "";

        /// <summary>Toast 承载控件（诊断/测试面；未打开 = null）。计时由 <see cref="Tick"/> 经 UIClock 驱动。</summary>
        public Toast ToastHost => _toast;

        /// <summary>帧步进：驱动已打开的 Toast 计时（与 UI 动效共用 <see cref="UIAnimationClock"/>）。</summary>
        public void Tick(float realDelta)
        {
            if (_disposed || _toast == null) return;
            _toast.Tick(UIAnimationClock.Delta);
        }

        /// <summary>Loading 作用域（Dispose = 计数回落；嵌套安全）。</summary>
        public readonly struct LoadingScope : IDisposable
        {
            private readonly FeedbackService _owner;

            internal LoadingScope(FeedbackService owner) => _owner = owner;

            public void Dispose() => _owner?.EndLoading();

            /// <summary>推送加载状态（文案/进度——语义见 <see cref="FeedbackService.ReportLoading"/>）。</summary>
            public void Report(string message = null, float? progress01 = null)
                => _owner?.ReportLoading(message, progress01);
        }

        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true;
            _ui.FormClosed -= OnFormClosed;
            _ui.RemoveBackInterceptor(TryCancelLoading);
            _dialogSettledExternally = true;
            _currentDialog?.SettleExternally();
            _currentDialog = null;
            _currentDialogFormId = 0;
            _dialogGate.Dispose();
            _loadingCts?.Dispose();
            _loadingCts = null;
        }
    }
}
