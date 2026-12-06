using System;
using System.Collections.Generic;
using System.Threading;
using Cysharp.Threading.Tasks;
using LiteFramework.Adapters.Unity;
using LiteFramework.Core.Diagnostics;
using LiteFramework.Core.Event;
using LiteFramework.Core.Logging;
using LiteFramework.Services.Content.Loading;
using LiteGame.HotFramework.Localization;
using LiteGame.HotFramework.UI.Anim;
using LiteGame.HotFramework.UI.Audio;
using LiteGame.HotFramework.UI.Input;
using LiteGame.HotFramework.UI.Mvp;
using UnityEngine;

namespace LiteGame.HotFramework.UI.Runtime
{
    public sealed class UILayerGroup
    {
        public const int DepthStride = 100;
        public string Name { get; }
        public int BaseDepth { get; }
        public Transform Root { get; }
        public List<UIForm> Open { get; } = new List<UIForm>(8);

        public UILayerGroup(string name, int baseDepth, Transform root)
        {
            Name = name;
            BaseDepth = baseDepth;
            Root = root;
        }

        public void RecalculateOrders()
        {
            for (int i = 0; i < Open.Count; i++)
                Open[i].AssignDepth(BaseDepth + i);
        }
    }

    /// <summary>
    /// 极简 UI 运行时内核：统一收口页面串行导航（Go/Replace/Back/CloseAll）、Back 拦截链、
    /// Prefab 租约加载、轻量 LRU 停渲染复用、层级排序、同层/跨层全屏遮挡停渲染、模态射线拦截与 MVP 绑定。
    /// </summary>
    public sealed class UIService : IModuleStats, IDisposable
    {
        public static readonly string[] DefaultGroupNames = { "Bottom", "Window", "Top", "System" };
        public const int DefaultMaxCachedForms = 4;

        private readonly IPageCatalog _catalog;
        private readonly Func<string, CancellationToken, UniTask<IUIPrefabLease>> _loadPrefab;
        private readonly ITransitionStrategy _transition;
        private readonly Func<ILocalizationService> _localeProvider;
        private readonly Action<string> _showToast;
        private readonly IEventBus _events;
        private readonly Action<UISoundKind, UIAudioPreset> _playUiAudio;
        private readonly UIPresenterRegistry _presenters;
        private readonly int _maxCachedForms;

        private readonly Transform _uiRoot;
        private readonly UILayerGroup[] _groups;
        private readonly Dictionary<int, UIForm> _active = new Dictionary<int, UIForm>(16);
        private readonly Dictionary<int, UIForm> _cached = new Dictionary<int, UIForm>(8);
        private readonly LinkedList<int> _lruOrder = new LinkedList<int>();
        private readonly Dictionary<int, IUIPrefabLease> _leases = new Dictionary<int, IUIPrefabLease>(16);
        private readonly HashSet<int> _inFlight = new HashSet<int>();
        private readonly HashSet<int> _transitioning = new HashSet<int>();
        private readonly HashSet<int> _modals = new HashSet<int>();
        private readonly List<UIForm> _tickSnapshot = new List<UIForm>(16);
        private readonly SemaphoreSlim _navGate = new SemaphoreSlim(1, 1);
        private readonly List<Func<bool>> _backInterceptors = new List<Func<bool>>(4);

        private bool _disposed;

        public UIService(
            IPageCatalog catalog,
            Func<string, CancellationToken, UniTask<IUIPrefabLease>> loadPrefab,
            ITransitionStrategy transitionStrategy = null,
            Func<ILocalizationService> localeProvider = null,
            Action<string> showToast = null,
            IEventBus events = null,
            Action<UISoundKind, UIAudioPreset> playUiAudio = null,
            UIPresenterRegistry presenters = null,
            int maxCachedForms = DefaultMaxCachedForms)
        {
            _catalog = catalog ?? throw new ArgumentNullException(nameof(catalog));
            _loadPrefab = loadPrefab ?? throw new ArgumentNullException(nameof(loadPrefab));
            _transition = transitionStrategy;
            _localeProvider = localeProvider;
            _showToast = showToast;
            _events = events;
            _playUiAudio = playUiAudio;
            _presenters = presenters;
            _maxCachedForms = Math.Max(0, maxCachedForms);

            _uiRoot = new GameObject("[UIRoot]").transform;
            if (Application.isPlaying) UnityEngine.Object.DontDestroyOnLoad(_uiRoot.gameObject);
            _groups = new UILayerGroup[DefaultGroupNames.Length];
            for (int i = 0; i < DefaultGroupNames.Length; i++)
            {
                var node = new GameObject(DefaultGroupNames[i]).transform;
                node.SetParent(_uiRoot, false);
                _groups[i] = new UILayerGroup(DefaultGroupNames[i], (i + 1) * UILayerGroup.DepthStride, node);
            }
            UIInput.EnsureEventSystem();
        }

        public Transform Root => _uiRoot;
        public int ActiveCount => _active.Count;
        public int CachedCount => _cached.Count;
        public int Executed { get; private set; }
        public bool IsModalOpen => TopModal() != null;
        public int TopModalId => TopModal()?.Id ?? 0;

        /// <summary>平台返回键（ESC）处理回调。</summary>
        public Func<UniTask<bool>> PlatformBack { get; set; }

        /// <summary>临时暂停 UI 输入（如冷启动开首屏期间），释放返回值后恢复。</summary>
        public IDisposable PauseInput()
        {
            var es = UnityEngine.EventSystems.EventSystem.current;
            if (es == null) return NullDisposable.Instance;
            bool prev = es.enabled;
            es.enabled = false;
            return new ActionDisposable(() => { if (es != null) es.enabled = prev; });
        }

        private sealed class NullDisposable : IDisposable
        {
            public static readonly NullDisposable Instance = new NullDisposable();
            public void Dispose() { }
        }

        private sealed class ActionDisposable : IDisposable
        {
            private Action _onDispose;
            public ActionDisposable(Action onDispose) => _onDispose = onDispose;
            public void Dispose() { _onDispose?.Invoke(); _onDispose = null; }
        }

        public event Action<int> FormClosed;

        public bool IsOpen(int formId) => _active.TryGetValue(formId, out UIForm f) && f.IsOpen;
        public UIForm Find(int formId) => _active.TryGetValue(formId, out UIForm f) ? f : null;

        public void RegisterModal(int formId)
        {
            _modals.Add(formId);
            RecomputeRaycastBlocking();
        }

        public void UnregisterModal(int formId)
        {
            if (_modals.Remove(formId))
                RecomputeRaycastBlocking();
        }

        public bool TryGetBackTarget(out int formId)
        {
            UIForm modal = TopModal();
            if (modal != null) { formId = modal.Id; return true; }

            for (int layer = _groups.Length - 1; layer >= 0; layer--)
            {
                List<UIForm> open = _groups[layer].Open;
                for (int i = open.Count - 1; i >= 0; i--)
                {
                    if (!open[i].IsOpen) continue;
                    formId = open[i].Id;
                    return true;
                }
            }
            formId = 0;
            return false;
        }

        /// <summary>追加返回键拦截器（返回 true 表示已消费，不再穿透关闭页面）。</summary>
        public void AddBackInterceptor(Func<bool> interceptor, bool prepend = false)
        {
            if (interceptor == null) return;
            if (prepend) _backInterceptors.Insert(0, interceptor);
            else _backInterceptors.Add(interceptor);
        }

        public void RemoveBackInterceptor(Func<bool> interceptor)
        {
            if (interceptor != null) _backInterceptors.Remove(interceptor);
        }

        public UniTask<UIForm> GoAsync(int formId, IUIData data = null, CancellationToken ct = default)
            => RunSerializedAsync(token => ShowCoreAsync(formId, data, token), ct);

        public UniTask<UIForm> ReplaceAsync(int formId, IUIData data = null, CancellationToken ct = default)
            => RunSerializedAsync(async token =>
            {
                if (TryGetBackTarget(out int topId) && topId == formId)
                    return Find(formId);

                if (topId != 0 && topId != formId)
                    await CloseCoreAsync(topId, token);

                return await ShowCoreAsync(formId, data, token);
            }, ct);

        public UniTask<bool> BackAsync(CancellationToken ct = default)
            => RunSerializedAsync(async token =>
            {
                for (int i = 0; i < _backInterceptors.Count; i++)
                {
                    if (_backInterceptors[i]()) return true;
                }
                if (!TryGetBackTarget(out int topId)) return false;
                return await CloseCoreAsync(topId, token);
            }, ct);

        public UniTask<bool> CloseIfOpenAsync(int formId, CancellationToken ct = default)
            => RunSerializedAsync(token => IsOpen(formId)
                ? CloseCoreAsync(formId, token)
                : UniTask.FromResult(false), ct);

        public UniTask CloseAllAsync(CancellationToken ct = default)
            => RunSerializedAsync(token =>
            {
                CloseAllImmediate();
                return UniTask.FromResult(true);
            }, ct);

        public UniTask<UIForm> ShowAsync(int formId, IUIData data = null, CancellationToken ct = default)
            => GoAsync(formId, data, ct);

        public UniTask<bool> CloseAsync(int formId, CancellationToken ct = default)
            => RunSerializedAsync(token => CloseCoreAsync(formId, token), ct);

        private async UniTask<T> RunSerializedAsync<T>(Func<CancellationToken, UniTask<T>> body, CancellationToken ct)
        {
            ThrowIfDisposed();
            await _navGate.WaitAsync(ct);
            try
            {
                ThrowIfDisposed();
                T result = await body(ct);
                Executed++;
                return result;
            }
            finally
            {
                if (!_disposed) _navGate.Release();
            }
        }

        private async UniTask<UIForm> ShowCoreAsync(int formId, IUIData data = null, CancellationToken ct = default)
        {
            ThrowIfDisposed();
            ct.ThrowIfCancellationRequested();
            if (_active.TryGetValue(formId, out UIForm existing) && existing.IsOpen)
                return existing;
            if (!_inFlight.Add(formId))
                throw new InvalidOperationException($"UIForm[{formId}] 正在加载中");

            PageDefinition info = _catalog.Get(formId);
            if (info == null)
            {
                _inFlight.Remove(formId);
                throw new InvalidOperationException($"UIForm[{formId}] 未在目录登记");
            }
            if (info.Layer < 0 || info.Layer >= _groups.Length)
            {
                _inFlight.Remove(formId);
                throw new ArgumentOutOfRangeException(nameof(formId), $"UIForm[{formId}] 层索引越界:{info.Layer}");
            }

            IUIPrefabLease lease = null;
            GameObject instance = null;
            UIForm form = null;
            bool reused = false;
            UILayerGroup group = _groups[info.Layer];
            try
            {
                if (_cached.TryGetValue(formId, out UIForm cachedForm))
                {
                    _cached.Remove(formId);
                    _lruOrder.Remove(formId);
                    form = cachedForm;
                    _leases.TryGetValue(formId, out lease);
                    reused = true;
                }
                else
                {
                    lease = await _loadPrefab(info.Location, ct);
                    if (_disposed || ct.IsCancellationRequested)
                    {
                        lease?.Release();
                        ct.ThrowIfCancellationRequested();
                        throw new ObjectDisposedException(nameof(UIService));
                    }
                    if (lease == null || lease.Prefab == null)
                        throw new InvalidOperationException($"UIForm[{formId}] 加载返回空 Prefab:{info.Location}");

                    instance = UnityEngine.Object.Instantiate(lease.Prefab, group.Root);
                    instance.name = info.Name;
                    Canvas canvas = instance.GetComponent<Canvas>()
                        ?? throw new InvalidOperationException($"UIForm[{formId}] Prefab 缺少 Canvas");
                    CanvasGroup canvasGroup = instance.GetComponent<CanvasGroup>()
                        ?? throw new InvalidOperationException($"UIForm[{formId}] Prefab 缺少 CanvasGroup");

                    IUIPageView view = instance.GetComponentInChildren<IUIPageView>(true);
                    IUIPagePresenter presenter = null;
                    if (view != null && _presenters != null)
                        _presenters.TryCreate(info.Id, view, out presenter);

                    form = new UIForm(info, instance, canvas, canvasGroup, view, presenter,
                        _events, _showToast, _playUiAudio);
                    _leases[formId] = lease;
                }

                group.Open.Add(form);
                _active[formId] = form;
                group.RecalculateOrders();

                bool hasShowTransition = _transition != null;
                if (hasShowTransition) _transitioning.Add(formId);
                RecomputeCoverageAndBlocking();

                form.InitializeAndShow(data, _localeProvider?.Invoke(), this);

                if (hasShowTransition)
                {
                    form.SetTransitionLock(true);
                    try { await _transition.PlayShow(form, ct); }
                    finally
                    {
                        form.SetTransitionLock(false);
                        _transitioning.Remove(formId);
                        RecomputeCoverageAndBlocking();
                    }
                }

                _events?.Publish(new UIFormOpenedEvent(form.Id, form.Info.Name));
                return form;
            }
            catch
            {
                _transitioning.Remove(formId);
                if (form != null)
                {
                    group.Open.Remove(form);
                    _active.Remove(formId);
                    _leases.Remove(formId);
                    form.CloseAndDestroy();
                }
                else if (instance != null)
                {
                    UnityObjects.Destroy(instance);
                }
                if (!reused || form != null)
                    lease?.Release();
                RecomputeCoverageAndBlocking();
                throw;
            }
            finally
            {
                _inFlight.Remove(formId);
            }
        }

        private async UniTask<bool> CloseCoreAsync(int formId, CancellationToken ct = default)
        {
            if (_disposed || !_active.TryGetValue(formId, out UIForm form)) return false;

            if (_transition != null && form.IsOpen && !ct.IsCancellationRequested)
            {
                _transitioning.Add(formId);
                RecomputeCoverageAndBlocking();
                form.SetTransitionLock(true);
                try { await _transition.PlayClose(form, ct); }
                catch (OperationCanceledException) { }
                finally
                {
                    form.SetTransitionLock(false);
                    _transitioning.Remove(formId);
                }
            }

            if (form.Info.CachePolicy == UICachePolicy.Lru && _maxCachedForms > 0 && !_disposed)
                return HideAndCache(formId, form);

            return RemoveAndDestroy(formId, form);
        }

        /// <summary>清空全部 LRU 缓存页面并归还 Prefab 租约（切大状态或释放内存时调用）。</summary>
        public void ClearCache()
        {
            while (_lruOrder.Count > 0)
            {
                int id = _lruOrder.Last.Value;
                _lruOrder.RemoveLast();
                if (_cached.TryGetValue(id, out UIForm form))
                {
                    _cached.Remove(id);
                    DestroyCachedForm(id, form);
                }
            }
            _cached.Clear();
        }

        public void CloseAllImmediate(bool clearCache = true)
        {
            for (int layer = _groups.Length - 1; layer >= 0; layer--)
            {
                List<UIForm> open = _groups[layer].Open;
                for (int i = open.Count - 1; i >= 0; i--)
                    RemoveAndDestroy(open[i].Id, open[i]);
            }
            if (clearCache) ClearCache();
        }

        public void Tick(float deltaTime)
        {
            if (_disposed) return;

            if (UIInput.BackPressedThisFrame() && PlatformBack != null)
                PlatformBack().ForgetLogged("UIService.PlatformBack");

            _tickSnapshot.Clear();
            foreach (UIForm form in _active.Values) _tickSnapshot.Add(form);
            for (int i = 0; i < _tickSnapshot.Count; i++)
            {
                if (_disposed) return;
                _tickSnapshot[i].Tick(deltaTime);
            }
            _tickSnapshot.Clear();
        }

        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true;
            PlatformBack = null;
            CloseAllImmediate(clearCache: true);
            _inFlight.Clear();
            _transitioning.Clear();
            _modals.Clear();
            _backInterceptors.Clear();
            _navGate.Dispose();
            if (_uiRoot != null) UnityObjects.Destroy(_uiRoot.gameObject);
        }

        public string StatsName => "ui";

        public void Snapshot(Dictionary<string, string> into)
        {
            if (into == null) return;
            into["ui.active"] = _active.Count.ToString();
            into["ui.cached"] = _cached.Count.ToString();
            into["ui.leases"] = _leases.Count.ToString();
            into["ui.modal"] = IsModalOpen ? TopModalId.ToString() : "none";
        }

        private bool HideAndCache(int formId, UIForm form)
        {
            if (!_active.Remove(formId)) return false;
            UILayerGroup group = _groups[form.Info.Layer];
            group.Open.Remove(form);
            group.RecalculateOrders();

            string name = form.Info.Name;
            try
            {
                form.HideForCache();
                _cached[formId] = form;
                _lruOrder.Remove(formId);
                _lruOrder.AddFirst(formId);
                EvictOverflowCache();
            }
            catch
            {
                _cached.Remove(formId);
                _lruOrder.Remove(formId);
                DestroyCachedForm(formId, form);
                throw;
            }
            finally
            {
                RecomputeCoverageAndBlocking();
                FormClosed?.Invoke(formId);
                _events?.Publish(new UIFormClosedEvent(formId, name));
            }
            return true;
        }

        private void EvictOverflowCache()
        {
            while (_cached.Count > _maxCachedForms && _lruOrder.Count > 0)
            {
                int victimId = _lruOrder.Last.Value;
                _lruOrder.RemoveLast();
                if (_cached.TryGetValue(victimId, out UIForm victim))
                {
                    _cached.Remove(victimId);
                    DestroyCachedForm(victimId, victim);
                }
            }
        }

        private void DestroyCachedForm(int formId, UIForm form)
        {
            try { form.CloseAndDestroy(); }
            finally
            {
                if (_leases.TryGetValue(formId, out IUIPrefabLease lease))
                {
                    _leases.Remove(formId);
                    lease?.Release();
                }
            }
        }

        private bool RemoveAndDestroy(int formId, UIForm form)
        {
            if (!_active.Remove(formId)) return false;
            UILayerGroup group = _groups[form.Info.Layer];
            group.Open.Remove(form);
            group.RecalculateOrders();

            string name = form.Info.Name;
            try { form.CloseAndDestroy(); }
            finally
            {
                if (_leases.TryGetValue(formId, out IUIPrefabLease lease))
                {
                    _leases.Remove(formId);
                    lease?.Release();
                }
                RecomputeCoverageAndBlocking();
                FormClosed?.Invoke(formId);
                _events?.Publish(new UIFormClosedEvent(formId, name));
            }
            return true;
        }

        private UIForm TopModal()
        {
            UIForm top = null;
            foreach (UIForm form in _active.Values)
            {
                if (!form.IsOpen || !_modals.Contains(form.Id)) continue;
                if (top == null || form.Canvas.sortingOrder > top.Canvas.sortingOrder) top = form;
            }
            return top;
        }

        private void RecomputeCoverageAndBlocking()
        {
            int coverOrder = int.MinValue;
            int settledCoverOrder = int.MinValue;
            for (int i = 0; i < _groups.Length; i++)
            {
                List<UIForm> open = _groups[i].Open;
                for (int j = 0; j < open.Count; j++)
                {
                    UIForm f = open[j];
                    if (!f.IsOpen || !f.Info.FullScreen) continue;
                    int order = f.Canvas.sortingOrder;
                    if (order > coverOrder) coverOrder = order;
                    if (!_transitioning.Contains(f.Id) && order > settledCoverOrder)
                        settledCoverOrder = order;
                }
            }

            for (int i = _groups.Length - 1; i >= 0; i--)
            {
                List<UIForm> open = _groups[i].Open;
                for (int j = 0; j < open.Count; j++)
                {
                    UIForm f = open[j];
                    int order = f.Canvas.sortingOrder;
                    bool shouldCover = order < coverOrder;
                    bool suppressRender = order < settledCoverOrder;
                    if (shouldCover) f.EnterCovered(suppressRender);
                    else if (f.State == UIFormState.Covered) f.EnterActiveFromCovered();
                }
            }

            RecomputeRaycastBlocking();
        }

        private void RecomputeRaycastBlocking()
        {
            int blockingOrder = int.MinValue;
            foreach (UIForm form in _active.Values)
            {
                if (!form.IsOpen) continue;
                if (form.Info.FullScreen || _modals.Contains(form.Id))
                    blockingOrder = Math.Max(blockingOrder, form.Canvas.sortingOrder);
            }
            foreach (UIForm form in _active.Values)
                if (form.CanvasGroup != null)
                    form.CanvasGroup.blocksRaycasts = form.Canvas.sortingOrder >= blockingOrder;
        }

        private void ThrowIfDisposed()
        {
            if (_disposed) throw new ObjectDisposedException(nameof(UIService));
        }
    }

    public sealed class ContentPrefabLease : IUIPrefabLease
    {
        private readonly AssetLease<GameObject> _lease;
        public GameObject Prefab => _lease.Asset;
        public ContentPrefabLease(AssetLease<GameObject> lease) => _lease = lease ?? throw new ArgumentNullException(nameof(lease));
        public void Release() => _lease.Dispose();
    }

    public static class UIPrefabLeases
    {
        public static IUIPrefabLease Unowned(GameObject prefab) => new UnownedLease(prefab);
        private sealed class UnownedLease : IUIPrefabLease
        {
            private GameObject _prefab;
            public GameObject Prefab => _prefab;
            public UnownedLease(GameObject prefab) => _prefab = prefab;
            public void Release() => _prefab = null;
        }
    }

    /// <summary>通用确认框端口（解耦产品业务层与具体反馈服务）。</summary>
    public interface IConfirmDialog
    {
        UniTask<bool> ShowAsync(string title, string message, string okText, string cancelText);
    }
}
