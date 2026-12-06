using System;
using System.Threading;
using LiteFramework.Adapters.Unity;
using LiteFramework.Core.Event;
using LiteGame.HotFramework.Localization;
using LiteGame.HotFramework.UI.Audio;
using LiteGame.HotFramework.UI.Localization;
using LiteGame.HotFramework.UI.Mvp;
using LiteGame.HotFramework.UI.Presentation;
using UnityEngine;
using UnityEngine.UI;

namespace LiteGame.HotFramework.UI.Runtime
{
    public enum UIFormState
    {
        Loading,
        Active,
        Covered,
        Hidden,
        Closed,
    }

    /// <summary>页面关闭后的缓存策略：默认直接销毁释放，高频页可启用轻量 LRU 停渲染复用。</summary>
    public enum UICachePolicy
    {
        Destroy = 0,
        Lru = 1,
    }

    /// <summary>按页面 ID 读取登记的定义。</summary>
    public interface IPageCatalog
    {
        PageDefinition Get(int id);
    }

    /// <summary>界面导航数据契约。</summary>
    public interface IUIData { }

    /// <summary>UI Prefab 租约：关闭销毁实例后释放底层引用计数。</summary>
    public interface IUIPrefabLease
    {
        GameObject Prefab { get; }
        void Release();
    }

    public sealed class PageDefinition
    {
        public int Id;
        public string Name;
        public string Location;
        public int Layer;
        public bool FullScreen;
        public UICachePolicy CachePolicy;
    }

    public sealed class UIFormOpenedEvent
    {
        public UIFormOpenedEvent(int formId, string name) { FormId = formId; Name = name ?? string.Empty; }
        public int FormId { get; }
        public string Name { get; }
    }

    public sealed class UIFormClosedEvent
    {
        public UIFormClosedEvent(int formId, string name) { FormId = formId; Name = name ?? string.Empty; }
        public int FormId { get; }
        public string Name { get; }
    }

    /// <summary>
    /// 极简页面实例宿主：托管 MVP（<see cref="IUIPageView"/> + <see cref="IUIPagePresenter"/>）、
    /// 声明式表现宿主与静态文案绑定。
    /// </summary>
    public sealed class UIForm
    {
        private readonly UIPresentationHost _presentationHost = new UIPresentationHost();
        private readonly GraphicRaycaster _raycaster;
        private UIStaticTextBinder _staticText;
        private CancellationTokenSource _displayCts;
        private int _displayGeneration;
        private bool _initialized;
        private bool _viewBound;
        private bool _transitionLocked;

        public UIForm(PageDefinition info, GameObject root, Canvas canvas, CanvasGroup group,
            IUIPageView view, IUIPagePresenter presenter, IEventBus appEvents,
            Action<string> toastHandler, Action<UISoundKind, UIAudioPreset> audioHandler)
        {
            Info = info ?? throw new ArgumentNullException(nameof(info));
            Root = root ? root : throw new ArgumentNullException(nameof(root));
            Canvas = canvas ? canvas : throw new ArgumentNullException(nameof(canvas));
            CanvasGroup = group ? group : throw new ArgumentNullException(nameof(group));
            _raycaster = root.GetComponent<GraphicRaycaster>();
            View = view;
            Presenter = presenter;
            Events = appEvents;
            ToastHandler = toastHandler;
            AudioHandler = audioHandler;
            State = UIFormState.Loading;
        }

        public int Id => Info.Id;
        public PageDefinition Info { get; }
        public GameObject Root { get; }
        public Canvas Canvas { get; }
        public CanvasGroup CanvasGroup { get; }
        public IUIPageView View { get; }
        public IUIPagePresenter Presenter { get; }
        public IEventBus Events { get; }
        public UIFormState State { get; private set; }
        public bool IsOpen => State == UIFormState.Active || State == UIFormState.Covered;
        public int DisplayGeneration => _displayGeneration;
        public CancellationToken DisplayToken => _displayCts?.Token ?? CancellationToken.None;
        public Action<string> ToastHandler { get; }
        public Action<UISoundKind, UIAudioPreset> AudioHandler { get; }

        public bool IsDisplayCurrent(int generation) => IsOpen && _displayGeneration == generation;

        public void ShowToast(string text)
        {
            if (ToastHandler == null)
                throw new InvalidOperationException($"UIForm[{Id}] 缺少 ToastHandler");
            ToastHandler(text);
        }

        public void PlayAudio(UISoundKind kind, UIAudioPreset overridePreset = null)
            => AudioHandler?.Invoke(kind, overridePreset);

        public void BindDynamicSubtree(Transform subtreeRoot) => _presentationHost.AttachSubtree(subtreeRoot);

        internal void AssignDepth(int sortingOrder)
        {
            Canvas.overrideSorting = true;
            Canvas.sortingOrder = sortingOrder;
        }

        internal void SetTransitionLock(bool locked)
        {
            _transitionLocked = locked;
            RecomputeInteractable();
        }

        internal void SetRenderEnabled(bool enabled)
        {
            if (Canvas != null) Canvas.enabled = enabled;
            if (_raycaster != null) _raycaster.enabled = enabled;
        }

        internal void InitializeAndShow(IUIData data, ILocalizationService locale, UIService ui)
        {
            _displayCts?.Dispose();
            _displayCts = new CancellationTokenSource();
            _displayGeneration++;

            if (!Root.activeSelf) Root.SetActive(true);
            SetRenderEnabled(true);
            CanvasGroup.alpha = 1f;
            State = UIFormState.Active;
            RecomputeInteractable();

            _staticText ??= new UIStaticTextBinder(Root.transform);
            if (locale != null) _staticText.Bind(locale, Events);

            _presentationHost.AttachRoot(Root.transform,
                new UIPresentationContext(Events, locale, AudioHandler));

            if (View != null)
            {
                if (!_initialized)
                {
                    View.ValidateBindings(name =>
                        throw new InvalidOperationException($"{View.GetType().Name} 缺少 Prefab 引用 {name}"));
                }
                View.BindViewContext(locale, BindDynamicSubtree);
                _viewBound = true;
            }

            if (Presenter != null)
            {
                if (!_initialized)
                {
                    Presenter.Bind(this, View, Events, locale, ui);
                    Presenter.BindLocale(locale);
                    Presenter.OnInit(data);
                }
                else
                {
                    Presenter.BindLocale(locale);
                }
                Presenter.OnShow(data);
            }

            _initialized = true;
            _presentationHost.NotifyShow();
            AudioHandler?.Invoke(UISoundKind.PageOpen, null);
        }

        internal void Tick(float deltaTime)
        {
            if (State == UIFormState.Active)
                Presenter?.OnUpdate(deltaTime);
        }

        internal void EnterCovered(bool suppressRender)
        {
            if (State == UIFormState.Active)
            {
                State = UIFormState.Covered;
                RecomputeInteractable();
                Presenter?.OnCover();
            }
            if (State == UIFormState.Covered)
                SetRenderEnabled(!suppressRender);
        }

        internal void EnterActiveFromCovered()
        {
            if (State != UIFormState.Covered) return;
            SetRenderEnabled(true);
            State = UIFormState.Active;
            RecomputeInteractable();
            Presenter?.OnReveal();
        }

        /// <summary>进入 LRU 缓存态：停渲染（不 SetActive(false)）、收口展示期订阅与表现，保留实例与已建网格。</summary>
        internal void HideForCache()
        {
            if (State == UIFormState.Hidden || State == UIFormState.Closed) return;
            bool wasOpen = IsOpen;
            State = UIFormState.Hidden;
            _displayGeneration++;
            CancelDisplayScope();
            RecomputeInteractable();
            if (CanvasGroup != null) CanvasGroup.blocksRaycasts = false;
            SetRenderEnabled(false);

            if (wasOpen) AudioHandler?.Invoke(UISoundKind.PageClose, null);
            try { Presenter?.OnHide(); }
            finally
            {
                if (_viewBound)
                {
                    _viewBound = false;
                    View?.UnbindViewContext();
                }
                _presentationHost.ResetAll();
                _presentationHost.Dispose();
                _staticText?.Unbind();
            }
        }

        internal void CloseAndDestroy()
        {
            if (State == UIFormState.Closed) return;
            bool wasOpen = IsOpen;
            State = UIFormState.Closed;
            _displayGeneration++;
            CancelDisplayScope();
            RecomputeInteractable();
            SetRenderEnabled(false);

            if (wasOpen) AudioHandler?.Invoke(UISoundKind.PageClose, null);
            try
            {
                if (wasOpen) Presenter?.OnHide();
            }
            finally
            {
                try { Presenter?.Dispose(); }
                finally
                {
                    if (_viewBound)
                    {
                        _viewBound = false;
                        View?.UnbindViewContext();
                    }
                    _presentationHost.ResetAll();
                    _presentationHost.Dispose();
                    _staticText?.Unbind();
                    _staticText = null;
                    if (Root != null) UnityObjects.Destroy(Root);
                }
            }
        }

        private void RecomputeInteractable()
        {
            if (CanvasGroup != null)
                CanvasGroup.interactable = State == UIFormState.Active && !_transitionLocked;
        }

        private void CancelDisplayScope()
        {
            CancellationTokenSource cts = _displayCts;
            _displayCts = null;
            if (cts == null) return;
            try { cts.Cancel(); }
            finally { cts.Dispose(); }
        }
    }
}
