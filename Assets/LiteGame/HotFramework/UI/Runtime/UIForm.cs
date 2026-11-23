using System;
using System.Threading;
using LiteFramework.Adapters.Unity;
using UnityEngine;
using UnityEngine.UI;
using LiteFramework.Core.Diagnostics;
using LiteFramework.Core.Event;
using LiteFramework.Core.Logging;
using LiteFramework.Core.Scope;
using LiteGame.HotFramework.Localization;
using LiteGame.HotFramework.UI.Localization;
using LiteFramework;

namespace LiteGame.HotFramework.UI.Runtime
{
    /// <summary>
    /// 界面运行时实例：状态机 + 逻辑持有 + 画布就位。
    /// </summary>
    public sealed class UIForm
    {
        public int Id { get; }
        public PageDefinition Info { get; }
        public UIFormState State { get; private set; }
        public GameObject Root { get; }
        public Canvas Canvas { get; }
        public CanvasGroup CanvasGroup { get; }
        public IUIFormLogic Logic { get; set; } = NullUIFormLogic.Instance;

        /// <summary>页面上下文（产品装配注入；框架不解释类型，null = 未装配——测试/工具）。</summary>
        public object PageContext { get; internal set; }

        internal Action<string> ToastHandler { get; set; }

        public void ShowToast(string text)
            => (ToastHandler ?? throw new InvalidOperationException("页面未注入 Toast 反馈入口"))(text);

        /// <summary>转场结束后复位到 Prefab 的位置。</summary>
        private readonly Vector2 _baselinePos;

        private ClientScope _displayScope;

        public int DisplayGeneration { get; private set; }
        public CancellationToken DisplayToken => _displayScope?.Token ?? CancellationToken.None;
        public bool IsDisplayCurrent(int generation) => generation == DisplayGeneration && IsOpen;

        public UIForm(PageDefinition info, GameObject root)
        {
            Info = info ?? throw new ArgumentNullException(nameof(info));
            Id = info.Id;
            Root = root ? root : throw new ArgumentNullException(nameof(root));

            // 缺失即 fail-fast（§7 视觉单一来源 / 制作规范 §2"页面根具有 Canvas、CanvasGroup"）： 运行时补的 Canvas 会绕过统一根缩放与排序配置，缺陷被藏到表现层才发现。
            Canvas = root.GetComponent<Canvas>()
                ?? throw new InvalidOperationException(
                    $"表单[{info.Id}] prefab 缺少 Canvas——页面根必须自带（制作规范 §2；运行时不得补建，§7）");
            Canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            Canvas.overrideSorting = true;
            CanvasGroup = root.GetComponent<CanvasGroup>()
                ?? throw new InvalidOperationException(
                    $"表单[{info.Id}] prefab 缺少 CanvasGroup——页面根必须自带（制作规范 §2；运行时不得补建，§7）");
            _baselinePos = root.transform is RectTransform rt ? rt.anchoredPosition : Vector2.zero;
        }

        // ---- 生命周期迁移（UIService 编排调用；守卫 + 逻辑回调定序）----。

        internal void PrepareForShow()
        {
            DisplayGeneration++;
            _displayScope = new ClientScope($"UIForm[{Id}].Display");
            _staticText = new UIStaticTextBinder(Root.transform);
            CanvasGroup.interactable = false;
            Root.SetActive(true);
            if (State == UIFormState.Loading) ResetShowVisual();
        }

        internal void ResetShowVisual()
        {
            CanvasGroup.alpha = 1f;
            if (Root.transform is RectTransform rect) rect.anchoredPosition = _baselinePos;
        }

        internal bool EnterActive(IUIData data)
        {
            Transit(UIFormState.Loading, UIFormState.Active);
            if (!SafeCall.TryInvoke(() => Logic.OnInit(this, data), $"UIForm[{Id}].OnInit")) return false;
            if (!IsOpen) return false;
            ApplyLocale();
            return IsOpen && SafeCall.TryInvoke(() => Logic.OnShow(data), $"UIForm[{Id}].OnShow");
        }

        internal Func<ILocalizationService> LocaleProvider { get; set; }
        internal IEventBus Events { get; set; }

        /// <summary>页面静态文案（<see cref="LTextKeyRef"/>）绑定；与逻辑语言注入同寿命，关闭即退订。</summary>
        private UIStaticTextBinder _staticText;

        /// <summary>每次打开提交前注入语言服务；实现 ILocaleBound 的逻辑才生效。</summary>
        private void ApplyLocale()
        {
            Func<ILocalizationService> provider = LocaleProvider;
            if (provider == null) return;

            ILocalizationService locale = SafeCall.Invoke(provider, $"UIForm[{Id}].LocaleProvider");
            if (locale == null)
            {
                _staticText?.Unbind();
                return;
            }

            if (Logic is ILocaleBound bound)
                SafeCall.Invoke(() => bound.BindLocale(locale), $"UIForm[{Id}].BindLocale");
            _staticText?.Bind(locale, Events);
        }

        /// <summary>是否仍逻辑打开（Active/Covered/Paused）：§4.1 展示状态独立于"可否关闭"——
        /// 遮盖与暂停都不改变关得掉的事实。</summary>
        public bool IsOpen => State is UIFormState.Active or UIFormState.Covered or UIFormState.Paused;

        internal void DropLogic()
        {
            try { Logic?.Release(); }
            finally
            {
                Logic = NullUIFormLogic.Instance;
                ToastHandler = null;
                PageContext = null;
                LocaleProvider = null;
                Events = null;
            }
        }

        internal void EnterPaused()
        {
            Transit(UIFormState.Active, UIFormState.Paused);
            if (CanvasGroup != null) CanvasGroup.interactable = false;   // 输入协调——暂停页锁定交互（§6.2）
            SafeCall.Invoke(() => Logic.OnPause(), $"UIForm[{Id}].OnPause");
        }

        internal void EnterActiveFromPaused()
        {
            Transit(UIFormState.Paused, UIFormState.Active);
            if (CanvasGroup != null) CanvasGroup.interactable = true;    // 恢复为协调计算值（无转场锁时即开）
            SafeCall.Invoke(() => Logic.OnShow(null), $"UIForm[{Id}].OnShow");
        }

        internal void EnterCovered()
        {
            Transit(UIFormState.Active, UIFormState.Covered);
            SafeCall.Invoke(() => Logic.OnCover(), $"UIForm[{Id}].OnCover");
        }

        internal void EnterActiveFromCovered()
        {
            Transit(UIFormState.Covered, UIFormState.Active);
            SafeCall.Invoke(() => Logic.OnReveal(), $"UIForm[{Id}].OnReveal");
        }

        internal void EnterClosing()
        {
            if (!IsOpen)
                throw new InvalidOperationException(
                    $"UIForm[{Id}] 非法状态迁移:{State} → Closing（仅 Active/Covered/Paused 可关闭）");
            State = UIFormState.Closing;
            SafeCall.Invoke(() => Logic.OnHide(), $"UIForm[{Id}].OnHide");
            _staticText?.Unbind();
            _displayScope?.Dispose();
            _displayScope = null;
            _subs?.Dispose();
            _subs = null;
        }

        private SubscriptionBag _subs;

        public SubscriptionBag Subscriptions
        {
            get
            {
                if (State == UIFormState.Disposed) throw new ObjectDisposedException(nameof(UIForm));
                if (State == UIFormState.Closing) throw new InvalidOperationException("界面关闭时不得新增订阅");
                return _subs ??= new SubscriptionBag();
            }
        }

        internal void DestroyInstance()
        {
            if (State == UIFormState.Disposed) return;
            State = UIFormState.Disposed;
            Exception failure = null;
            Attempt(DropLogic);
            Attempt(() => _staticText?.Unbind());
            _staticText = null;
            Attempt(() => _displayScope?.Dispose());
            _displayScope = null;
            Attempt(() => _subs?.Dispose());
            _subs = null;
            if (Root != null)
            {
                Attempt(() => Root.SetActive(false));
                Attempt(() => UnityObjects.Destroy(Root));
            }
            if (failure != null) Log.Error(failure, $"UIForm[{Id}].Destroy");

            void Attempt(Action cleanup)
            {
                try { cleanup(); }
                catch (Exception error) { failure = failure == null ? error : new AggregateException(failure, error); }
            }
        }

        /// <summary>OnUpdate 派发（UIService.Tick，仅 Active 态会走到这里）。</summary>
        internal void RaiseUpdate(float deltaTime)
        {
            SafeCall.Invoke(() => Logic.OnUpdate(deltaTime), $"UIForm[{Id}].OnUpdate");
        }

        internal void AssignDepth(int sortingOrder)
        {
            if (Canvas != null) Canvas.sortingOrder = sortingOrder;
        }

        private void Transit(UIFormState from, UIFormState to)
        {
            if (State != from)
                throw new InvalidOperationException($"UIForm[{Id}] 非法状态迁移:{State} → {to}（期望自 {from}）");
            State = to;
        }
    }

    public enum UIFormState
    {
        Loading,
        Active,
        Covered,
        Paused,
        Closing,
        Disposed,
    }

    /// <summary>空逻辑（无 C# 逻辑时的占位——前壳可独立运行）。</summary>
    public sealed class NullUIFormLogic : IUIFormLogic
    {
        public static readonly NullUIFormLogic Instance = new NullUIFormLogic();

        private NullUIFormLogic() { }

        public void OnInit(UIForm form, IUIData data) { }
        public void OnShow(IUIData data) { }
        public void OnUpdate(float deltaTime) { }
        public void OnPause() { }
        public void OnCover() { }
        public void OnReveal() { }
        public void OnHide() { }
    }

    /// <summary>
    /// 页面逻辑解析与绑定（原"换表"域随页面 C# 化退出）：prefab 自带 C# 逻辑优先 → 可选 resolver（仅测试）
    /// → NullLogic；语言、页面上下文与反馈入口在 OnInit 之前注入。
    /// </summary>
    internal sealed class UIFormLogicBinder
    {
        private readonly Func<PageDefinition, IUIFormLogic> _resolver;
        private readonly Action<string> _showToast;
        private readonly Func<ILocalizationService> _localeProvider;   // LText 装配缝（null = 不注入）
        private readonly Func<PageDefinition, object> _pageContextProvider;   // 页面上下文装配缝（null = 不注入）
        private readonly IEventBus _events;

        public UIFormLogicBinder(Func<PageDefinition, IUIFormLogic> resolver = null,
            Func<ILocalizationService> localeProvider = null,
            Func<PageDefinition, object> pageContextProvider = null, Action<string> showToast = null,
            IEventBus events = null)
        {
            _resolver = resolver;
            _showToast = showToast;
            _localeProvider = localeProvider;
            _pageContextProvider = pageContextProvider;
            _events = events;
        }

        /// <summary>新实例绑定：解析逻辑并注入语言、页面上下文与反馈入口。</summary>
        public void BindNew(UIForm form)
        {
            form.Logic = Resolve(form.Info, form.Root);
            form.LocaleProvider = _localeProvider;
            form.Events = _events;
            form.PageContext = _pageContextProvider?.Invoke(form.Info);
            form.ToastHandler = _showToast;
        }

        /// <summary>逻辑解析：prefab 自带组件优先；可选 resolver 只服务测试/工具装配。</summary>
        private IUIFormLogic Resolve(PageDefinition info, UnityEngine.GameObject root)
        {
            if (root != null)
            {
                var carried = root.GetComponentInChildren<IUIFormLogic>(true);
                if (carried != null) return carried;
            }

            if (_resolver == null) return NullUIFormLogic.Instance;
            try
            {
                return _resolver(info) ?? NullUIFormLogic.Instance;
            }
            catch (Exception ex)
            {
                Log.Error("界面逻辑解析失败[" + (info != null ? info.Name : "?") + "]:" + ex.Message, LogTag.UI);
                return NullUIFormLogic.Instance;
            }
        }
    }
}
