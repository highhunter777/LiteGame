using System;
using System.Collections.Generic;
using System.Threading;
using Cysharp.Threading.Tasks;
using LiteFramework.Adapters.Unity;
using LiteFramework.Core.Clock;
using LiteFramework.Core.Diagnostics;
using LiteFramework.Core.Event;
using LiteFramework.Core.Logging;
using LiteGame.HotFramework.Localization;
using LiteGame.HotFramework.UI.Navigation;
using LiteGame.HotFramework.UI.Anim;
using UnityEngine;
using LiteFramework;
using LiteFramework.Services.Content.Loading;

namespace LiteGame.HotFramework.UI.Runtime
{
    /// <summary>Owns each displayed page and its prefab lease until the page closes.</summary>
    public sealed class UIService : IDisposable, ITickable, IModuleStats
    {
        public static readonly IReadOnlyList<string> GroupNames = Array.AsReadOnly(new[] { "Bottom", "Window", "Top", "System" });

        public enum CloseReason { User, Back, Replace, ScopeExit, Reload, Shutdown }

        private readonly IPageCatalog _catalog;
        private readonly Func<string, CancellationToken, UniTask<IUIPrefabLease>> _loadPrefab;
        private readonly UIFormLogicBinder _logic;
        private readonly UITransitionRunner _transitions;
        private readonly IPopInterceptor _pop;
        private readonly UILayerGroup[] _groups;
        private readonly Transform _root;
        private readonly UIModalStack _modals;
        private readonly UICoverageResolver _coverage;
        private readonly Dictionary<int, Page> _pages = new Dictionary<int, Page>();
        private readonly Dictionary<int, CancellationTokenSource> _opening = new Dictionary<int, CancellationTokenSource>();
        private readonly HashSet<Page> _closing = new HashSet<Page>();
        private readonly List<UIForm> _tickSnapshot = new List<UIForm>();
        private bool _disposed;
        private bool _closingAll;

        public UIService(IPageCatalog catalog,
            DefaultLayerStrategy layerStrategy = null,
            ITransitionStrategy transitionStrategy = null,
            IPopInterceptor popInterceptor = null,
            Func<PageDefinition, IUIFormLogic> logicResolver = null,
            float transitionMaxDuration = UITransitionRunner.DefaultMaxDuration,
            Func<string, CancellationToken, UniTask<IUIPrefabLease>> loadPrefab = null,
            Func<ILocalizationService> localeProvider = null,
            Func<PageDefinition, object> pageContextProvider = null,
            Action<string> showToast = null,
            IEventBus events = null)
        {
            _catalog = catalog ?? throw new ArgumentNullException(nameof(catalog));
            _loadPrefab = loadPrefab ?? throw new ArgumentNullException(nameof(loadPrefab));
            _pop = popInterceptor ?? new DefaultPopInterceptor();
            _logic = new UIFormLogicBinder(logicResolver, localeProvider, pageContextProvider, showToast, events);
            _transitions = new UITransitionRunner(transitionStrategy, transitionMaxDuration);
            _groups = UILayerGroupFactory.Create(GroupNames, layerStrategy, out _root);
            _modals = new UIModalStack(this);
            _coverage = new UICoverageResolver(_groups, Focus);
        }

        public UIFocusCoordinator Focus { get; } = new UIFocusCoordinator();
        public event Action<int> FormClosed;

        /// <summary>Product callers enter through UINavigationController. Direct calls must not overlap for the same page.</summary>
        public async UniTask<UIForm> ShowAsync(int formId, IUIData data = null, CancellationToken ct = default)
        {
            ThrowIfDisposed();
            ct.ThrowIfCancellationRequested();
            if (_closingAll)
                throw new UIOpenException(UIOpenFailure.Canceled, formId, "UI 页面正在统一关闭");
            if (_opening.ContainsKey(formId))
                throw new UIOpenException(UIOpenFailure.Busy, formId, $"页面 [{formId}] 正在打开");
            if (_pages.TryGetValue(formId, out var existing)) return existing.Form;

            var info = _catalog.Get(formId);
            var group = GetGroup(info.Layer);
            CheckCapacity(formId, group);
            using var opening = CancellationTokenSource.CreateLinkedTokenSource(ct);
            _opening.Add(formId, opening);
            var token = opening.Token;
            bool committed = false;
            Page page = null;
            IUIPrefabLease lease = null;
            GameObject root = null;
            try
            {
                lease = await LoadPrefabAsync(info, token).AttachExternalCancellation(token);
                token.ThrowIfCancellationRequested();
                CheckCapacity(formId, group);
                root = UnityEngine.Object.Instantiate(lease.Prefab, group.Root);
                var form = new UIForm(info, root);
                page = new Page(form, lease);
                root = null;
                lease = null;
                token.ThrowIfCancellationRequested();
                _pages.Add(formId, page);
                _logic.BindNew(form);
                token.ThrowIfCancellationRequested();
                form.PrepareForShow();
                token.ThrowIfCancellationRequested();

                var outgoing = info.FullScreen ? FindPreviousFullScreen(group) : null;
                group.Stack.Push(form);
                group.RecalculateOrders();
                bool initialized = form.EnterActive(data);
                token.ThrowIfCancellationRequested();
                if (!initialized)
                    throw new UIOpenException(UIOpenFailure.InitFailed, formId, $"页面 [{formId}] 初始化失败");
                RefreshVisibility();
                await _transitions.PlayAsync(form, showing: true, token);
                token.ThrowIfCancellationRequested();

                if (outgoing != null) RemovePage(outgoing);
                token.ThrowIfCancellationRequested();
                form.CanvasGroup.interactable = form.State != UIFormState.Paused;
                if (form.State == UIFormState.Active && form.CanvasGroup.blocksRaycasts)
                    Focus.OnFormActivated(form);
                token.ThrowIfCancellationRequested();
                committed = true;
                return form;
            }
            catch (OperationCanceledException) when (opening.IsCancellationRequested && !ct.IsCancellationRequested)
            {
                throw new UIOpenException(UIOpenFailure.Canceled, formId, $"页面 [{formId}] 打开已取消");
            }
            finally
            {
                try
                {
                    if (page != null && !committed)
                        RemovePage(page, notify: false);
                    if (root != null) Cleanup(() => DestroyRoot(root));
                    if (lease != null) Cleanup(lease.Release);
                }
                finally { _opening.Remove(formId); }
            }
        }

        private async UniTask<IUIPrefabLease> LoadPrefabAsync(PageDefinition info, CancellationToken ct)
        {
            try
            {
                var lease = await _loadPrefab(info.Location, ct);
                if (ct.IsCancellationRequested)
                {
                    if (lease != null) Cleanup(lease.Release);
                    ct.ThrowIfCancellationRequested();
                }
                return lease ?? throw new InvalidOperationException("Prefab 加载器返回了空租约");
            }
            catch (OperationCanceledException) { throw; }
            catch (Exception ex)
            {
                throw new UIOpenException(UIOpenFailure.LoadFailed, info.Id, $"页面加载失败 [{info.Location}]", ex);
            }
        }

        public UniTask CloseAsync(int formId, CloseReason reason = CloseReason.User)
            => CloseAsync(formId, reason, default);

        internal async UniTask CloseAsync(int formId, CloseReason reason, CancellationToken ct)
        {
            ThrowIfDisposed();
            ct.ThrowIfCancellationRequested();
            _pages.TryGetValue(formId, out var page);
            bool cancelledOpen = _opening.TryGetValue(formId, out var opening);
            if (cancelledOpen) Cleanup(opening.Cancel);
            if (page == null)
            {
                if (cancelledOpen) return;
                throw new KeyNotFoundException($"页面 [{formId}] 未打开");
            }

            if (cancelledOpen || reason is CloseReason.ScopeExit or CloseReason.Reload or CloseReason.Shutdown)
            {
                RemovePage(page, notify: !cancelledOpen);
                return;
            }
            if (!_closing.Add(page)) return;

            try
            {
                var form = page.Form;
                if (!_pop.CanClose(form) || !form.IsOpen) return;
                form.CanvasGroup.interactable = false;
                try
                {
                    // Once accepted, finish closing even if the requesting navigation is cancelled.
                    await _transitions.PlayAsync(form, showing: false, form.DisplayToken);
                }
                catch (OperationCanceledException) when (!form.IsOpen) { }
                finally { RemovePage(page); }
            }
            finally { _closing.Remove(page); }
        }

        public async UniTask CloseAllOpen(CloseReason reason = CloseReason.ScopeExit)
        {
            ThrowIfDisposed();
            if (_closingAll) return;
            _closingAll = true;
            try
            {
                CancelPendingOpens();
                foreach (var page in new List<Page>(_pages.Values))
                {
                    if (_disposed) break;
                    try { await CloseAsync(page.Form.Id, reason); }
                    catch (Exception ex) { Log.Error(ex, "UI close all", LogTag.UI); }
                }
            }
            finally { _closingAll = false; }
        }

        public UniTask ShutdownAsync()
        {
            Dispose();
            return UniTask.CompletedTask;
        }

        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true;
            CancelPendingOpens();
            foreach (var page in new List<Page>(_pages.Values)) RemovePage(page);
            _tickSnapshot.Clear();
            if (_root != null) Cleanup(() => DestroyRoot(_root.gameObject));
        }

        private void CancelPendingOpens()
        {
            foreach (var opening in new List<CancellationTokenSource>(_opening.Values))
                Cleanup(() => { if (!opening.IsCancellationRequested) opening.Cancel(); });
        }

        private void RemovePage(Page page, bool notify = true)
        {
            var form = page.Form;
            if (page.Released) return;
            page.Released = true;
            bool registered = _pages.TryGetValue(form.Id, out var current) && ReferenceEquals(page, current);
            if (registered) _pages.Remove(form.Id);

            var group = GetGroup(form.Info.Layer);
            if (group.Stack.Remove(form)) Cleanup(group.RecalculateOrders);
            bool wasOpen = form.IsOpen;
            if (form.CanvasGroup != null)
            {
                form.CanvasGroup.interactable = false;
                form.CanvasGroup.blocksRaycasts = false;
            }
            if (wasOpen) Cleanup(form.EnterClosing);
            Cleanup(() => Focus.OnFormClosed(form));
            Cleanup(form.DestroyInstance);
            Cleanup(page.Lease.Release);
            if (registered && !_disposed) Cleanup(RefreshVisibility);
            if (registered && wasOpen && notify) Cleanup(() => FormClosed?.Invoke(form.Id));
        }

        private static void DestroyRoot(GameObject root)
        {
            try { root.SetActive(false); }
            finally { UnityObjects.Destroy(root); }
        }

        private static void Cleanup(Action action)
        {
            try { action(); }
            catch (Exception ex) { Log.Error(ex, "UI cleanup", LogTag.UI); }
        }

        public bool IsOpen(int formId) => _pages.TryGetValue(formId, out var page) && page.Form.IsOpen;

        public void Pause(int formId)
        {
            var form = RequireOpen(formId);
            form.EnterPaused();
            if (form.IsOpen) Focus.OnFormSuspended(form);
        }

        public void Resume(int formId)
        {
            var form = RequireOpen(formId);
            form.EnterActiveFromPaused();
            if (!form.IsOpen) return;
            if (_opening.ContainsKey(formId) || _closing.Contains(_pages[formId]))
                form.CanvasGroup.interactable = false;
            Focus.OnFormRevealed(form);
        }

        public void BringToFront(int formId)
        {
            var form = RequireOpen(formId);
            var group = GetGroup(form.Info.Layer);
            if (!group.Stack.Remove(form)) return;
            group.Stack.Push(form);
            group.RecalculateOrders();
            _modals.RecomputeBlocking();
        }

        public void RegisterModal(int formId)
        {
            ThrowIfDisposed();
            _modals.Register(formId);
            _modals.RecomputeBlocking();
        }

        public void UnregisterModal(int formId)
        {
            ThrowIfDisposed();
            _modals.Unregister(formId);
            _modals.RecomputeBlocking();
        }

        public bool IsModalOpen => _modals.IsModalOpen;
        public int TopModalId => _modals.TopModalId;
        public bool TryGetBackTarget(out int formId) => _modals.TryGetBackTarget(out formId);

        internal void CollectOpen(List<UIForm> into)
        {
            foreach (var page in _pages.Values)
                if (page.Form.IsOpen) into.Add(page.Form);
        }

        internal IReadOnlyList<UIForm> StackOf(int layer) => _groups[layer].Stack.Open;
        internal int HighestLayer => _groups.Length - 1;

        private UILayerGroup GetGroup(int layer)
        {
            if (layer < 0 || layer >= _groups.Length) throw new ArgumentOutOfRangeException(nameof(layer));
            return _groups[layer];
        }

        private static void CheckCapacity(int formId, UILayerGroup group)
        {
            if (group.IsFull)
                throw new UIOpenException(UIOpenFailure.Rejected, formId, $"UI 层级 [{group.Name}] 已满");
        }

        private UIForm RequireOpen(int formId)
        {
            ThrowIfDisposed();
            if (!_pages.TryGetValue(formId, out var page) || !page.Form.IsOpen)
                throw new InvalidOperationException($"页面 [{formId}] 未打开");
            return page.Form;
        }

        private void RefreshVisibility()
        {
            _coverage.Recompute();
            _modals.RecomputeBlocking();
        }

        private Page FindPreviousFullScreen(UILayerGroup group)
        {
            var open = group.Stack.Open;
            for (int i = open.Count - 1; i >= 0; i--)
                if (open[i].Info.FullScreen && open[i].IsOpen) return _pages[open[i].Id];
            return null;
        }

        internal void ThrowIfDisposed()
        {
            if (_disposed) throw new ObjectDisposedException(nameof(UIService));
        }

        public void Tick(float deltaTime)
        {
            if (_disposed) return;
            Focus.Tick();
            _tickSnapshot.Clear();
            CollectOpen(_tickSnapshot);
            for (int i = 0; i < _tickSnapshot.Count; i++)
            {
                var form = _tickSnapshot[i];
                if (form.State == UIFormState.Active && !_opening.ContainsKey(form.Id)) form.RaiseUpdate(deltaTime);
            }
        }

        public string StatsName => "UI";

        public void Snapshot(Dictionary<string, string> into)
        {
            into.Clear();
            into["页面"] = _pages.Count.ToString();
            into["打开中"] = _opening.Count.ToString();
            into["关闭中"] = _closing.Count.ToString();
        }

        private sealed class Page
        {
            public readonly UIForm Form;
            public readonly IUIPrefabLease Lease;
            public bool Released;

            public Page(UIForm form, IUIPrefabLease lease)
            {
                Form = form;
                Lease = lease;
            }
        }
    }

    /// <summary>UI 打开操作的失败分类（《UI框架总设计》§4.3——失败抛类型化异常，不返回 null 表示进行中）。</summary>
    public enum UIOpenFailure
    {
        /// <summary>权威取消：Close 对在途打开 / 全部等待者退出 / Scope 退出（§4.3）。</summary>
        Canceled = 0,

        /// <summary>prefab 加载失败（含根因，已含 location）。</summary>
        LoadFailed = 1,

        /// <summary>OnInit/OnShow 失败——已回滚（半成品不入池、不进字典，§4.1）。</summary>
        InitFailed = 2,

        /// <summary>同界面打开在途且数据不同——首请求持有数据（§4.3 数据冲突不静默覆盖）。</summary>
        Busy = 3,

        /// <summary>请求被拒绝：Shutdown 后不接入 / 层级组容量不足等（拒绝发生在创建/入栈/OnShow 之前）。</summary>
        Rejected = 4,

        /// <summary>导航排队等待超时（§4.3"队列有上限、等待超时和可观测拒绝结果"——等待超时未被调度即失败）。</summary>
        Timeout = 5,
    }

    /// <summary>
    /// UI 打开操作的类型化失败（§4.3：携带 formId 与失败分类；调用方按分类决定重试/放弃/上报，不猜 null）。
    /// 继承 <see cref="InvalidOperationException"/>：与既有 fail-fast 断言/捕获点兼容（打开失败本就是非法状态操作的一种）。
    /// </summary>
    public sealed class UIOpenException : InvalidOperationException
    {
        /// <summary>失败分类。</summary>
        public UIOpenFailure Reason { get; }

        /// <summary>目标界面 id。</summary>
        public int FormId { get; }

        public UIOpenException(UIOpenFailure reason, int formId, string message, Exception inner = null)
            : base(message, inner)
        {
            Reason = reason;
            FormId = formId;
        }
    }

    /// <summary>
    /// 内容服务租约的 UI 适配（装配点绑定：<see cref="IContentService"/>.AcquireAsync&lt;GameObject&gt; →
    /// AssetLease 转 IUIPrefabLease——UIService 不感知内容服务类型，只认可释放句柄）。
    /// </summary>
    public sealed class ContentPrefabLease : IUIPrefabLease
    {
        private readonly AssetLease<GameObject> _lease;

        public GameObject Prefab => _lease.Asset;

        public ContentPrefabLease(AssetLease<GameObject> lease)
        {
            _lease = lease ?? throw new ArgumentNullException(nameof(lease));
        }

        public void Release() => _lease.Dispose();
    }

    /// <summary>
    /// 租约工厂：无主租约（Release 为 no-op）——编辑器工具/测试替身用（对象不经内容服务加载，
    /// 无底层引用可归）。生产主链一律走 <see cref="ContentPrefabLease"/>。
    /// </summary>
    public static class UIPrefabLeases
    {
        public static IUIPrefabLease Unowned(GameObject prefab) => new UnownedLease(prefab);

        private sealed class UnownedLease : IUIPrefabLease
        {
            private GameObject _prefab;
            public GameObject Prefab => _prefab;
            public UnownedLease(GameObject prefab) => _prefab = prefab;
            public void Release() => _prefab = null;   // 无底层引用——只断引用（对象归创建方管理）
        }
    }
}
