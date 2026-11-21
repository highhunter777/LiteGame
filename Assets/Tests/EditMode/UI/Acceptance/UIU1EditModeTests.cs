using System;
using System.Collections.Generic;
using System.Threading;
using Cysharp.Threading.Tasks;
using LiteFramework.Services.UI.Form;
using LiteFramework.Services.UI.Layer;
using LiteFramework.Services.UI.Navigation;
using LiteFramework.Services.UI.Service;
using LiteFramework.Services.UI.Transition;
using LiteTesting;
using LiteTesting.Unity;
using NUnit.Framework;
using UnityEngine;

namespace LiteGame.Tests.EditMode
{
    [Category("ClientSimplification")]
    public sealed class UIU1EditModeTests : UnityTestBase
    {
        [TearDown]
        protected void KillUiRoots()
        {
            foreach (var go in UnityEngine.Object.FindObjectsOfType<GameObject>())
                if (go.name == "[UIRoot]") UnityEngine.Object.DestroyImmediate(go);
        }

        // ---- 替身 ----

        private sealed class MimicTransition : ITransitionStrategy
        {
            public UniTask PlayShow(UIForm form, CancellationToken ct) { form.CanvasGroup.alpha = 1f; return UniTask.CompletedTask; }
            public UniTask PlayClose(UIForm form, CancellationToken ct) { form.CanvasGroup.alpha = 0f; return UniTask.CompletedTask; }
        }

        private sealed class RecordingLogic : IUIFormLogic
        {
            public int OnHideCount;
            public Action<float> OnUpdateHook;
            public void OnInit(UIForm form, IUIData data) { }
            public void OnShow(IUIData data) { }
            public void OnUpdate(float deltaTime) => OnUpdateHook?.Invoke(deltaTime);
            public void OnPause() { }
            public void OnCover() { }
            public void OnReveal() { }
            public void OnHide() => OnHideCount++;
        }

        private sealed class FakeCatalog : IPageCatalog
        {
            private readonly Dictionary<int, PageDefinition> _rows = new Dictionary<int, PageDefinition>();
            public void Add(int id, int layer = 1, bool fullScreen = false)
                => _rows[id] = new PageDefinition { Id = id, Layer = layer, FullScreen = fullScreen, Location = "x" + id};
            public PageDefinition Get(int id)
                => _rows.TryGetValue(id, out var r) ? r : throw new KeyNotFoundException($"FakeCatalog 无行:{id}");
        }

        /// <summary>门控加载器：加载挂起在 UTCS 上（定向续延——测试控制"加载窗口期"）；
        /// 履行加载契约的取消语义（§4.3：ct 贯穿加载全程——权威取消时以 OCE 完成挂起任务）；
        /// 返回**租约**（U1-②：UIService 加载口契约为 IUIPrefabLease——Unowned 便于断言释放计数）。</summary>
        private sealed class GateLoader
        {
            public int Calls;
            public int Releases;
            public CancellationToken LastWorkCt;
            private UniTaskCompletionSource<IUIPrefabLease> _pending;
            private CancellationTokenRegistration _registration;

            public Func<string, CancellationToken, UniTask<IUIPrefabLease>> Loader => (loc, ct) =>
            {
                Calls++;
                LastWorkCt = ct;
                _pending = new UniTaskCompletionSource<IUIPrefabLease>();
                _registration.Dispose();
                _registration = ct.Register(() => _pending.TrySetException(new OperationCanceledException(ct)));
                return _pending.Task;
            };

            public void Deliver(IUIPrefabLease lease) => _pending?.TrySetResult(lease);
            public void Deliver(GameObject prefab) => Deliver(UIPrefabLeases.Unowned(prefab));
            public void Fail(Exception ex) => _pending?.TrySetException(ex);
        }

        /// <summary>计数租约：Release 次数可断言（U1-② 泄漏口径）。</summary>
        private sealed class CountingLease : IUIPrefabLease
        {
            public GameObject Prefab { get; }
            public int Releases;
            public CountingLease(GameObject prefab) => Prefab = prefab;
            public void Release() => Releases++;
        }

        private GameObject FakePrefab(string name)
            => Scope.CreateGameObject(name, typeof(RectTransform), typeof(Canvas), typeof(CanvasGroup));

        private static T Await<T>(UniTask<T> task, UIService service, int maxTicks = 10)
        {
            for (int i = 0; i < maxTicks && task.Status == UniTaskStatus.Pending; i++) service.Tick(0.05f);
            Assert.AreNotEqual(UniTaskStatus.Pending, task.Status, "任务未完成——用例时序有误");
            return task.GetAwaiter().GetResult();
        }

        private static void Await(UniTask task, UIService service, int maxTicks = 10)
        {
            for (int i = 0; i < maxTicks && task.Status == UniTaskStatus.Pending; i++) service.Tick(0.05f);
            Assert.AreNotEqual(UniTaskStatus.Pending, task.Status, "任务未完成——用例时序有误");
            task.GetAwaiter().GetResult();
        }

        private UIService Service(FakeCatalog catalog, GateLoader loader, RecordingLogic logic = null,
            IPopInterceptor pop = null)
            => new UIService(catalog,
                transitionStrategy: new MimicTransition(),
                popInterceptor: pop,
                logicResolver: _ => logic ?? new RecordingLogic(),
                loadPrefab: loader.Loader);
        // ---- 重复打开 ----

        [Test]
        [Category(TestCategory.Contract)]
        public void 并发Show_在途重复请求Busy_已打开返回现有实例()
        {
            var catalog = new FakeCatalog(); catalog.Add(1);
            var loader = new GateLoader();
            using var service = Service(catalog, loader);

            var opening = service.ShowAsync(1);
            var duplicate = Assert.Throws<UIOpenException>(() => service.ShowAsync(1).GetAwaiter().GetResult());
            Assert.AreEqual(UIOpenFailure.Busy, duplicate.Reason);
            Assert.AreEqual(1, loader.Calls);

            loader.Deliver(FakePrefab("p1"));
            var form = Await(opening, service);
            Assert.IsNotNull(form);
            Assert.AreSame(form, Await(service.ShowAsync(1), service));
            Assert.AreEqual(1, loader.Calls);
        }

        [Test]
        [Category(TestCategory.Contract)]
        public void 并发Show数据不同_首请求持有数据_后续Busy()
        {
            var catalog = new FakeCatalog(); catalog.Add(1);
            var loader = new GateLoader();
            var service = Service(catalog, loader);
            var dataB = new FakeData();

            var t1 = service.ShowAsync(1, null);
            var ex = Assert.Throws<UIOpenException>(() => service.ShowAsync(1, dataB).GetAwaiter().GetResult());
            Assert.AreEqual(UIOpenFailure.Busy, ex.Reason, "数据冲突不静默覆盖——首请求持有数据（§4.3）");

            loader.Deliver(FakePrefab("p1"));
            Await(t1, service);                              // 首请求不受 Busy 影响
            Await(service.CloseAsync(1), service);
        }

        private sealed class FakeData : IUIData { }

        // ---- 取消语义 ----

        [Test]
        [Category(TestCategory.Contract)]
        public void 调用方取消在途打开_释放页面身份供重试()
        {
            var catalog = new FakeCatalog(); catalog.Add(1);
            var loader = new GateLoader();
            using var service = Service(catalog, loader);
            using var cts = new CancellationTokenSource();

            var opening = service.ShowAsync(1, ct: cts.Token);
            cts.Cancel();
            Assert.Catch<OperationCanceledException>(() => Await(opening, service));
            Assert.IsTrue(loader.LastWorkCt.IsCancellationRequested);
            Assert.IsFalse(service.IsOpen(1));

            var retry = service.ShowAsync(1);
            loader.Deliver(FakePrefab("p1"));
            Assert.IsNotNull(Await(retry, service));
            Assert.AreEqual(2, loader.Calls);
        }

        [Test]
        [Category(TestCategory.Contract)]
        public void 加载忽略取消_迟到租约仍释放()
        {
            var catalog = new FakeCatalog(); catalog.Add(1);
            var delivery = new UniTaskCompletionSource<IUIPrefabLease>();
            using var service = new UIService(catalog, loadPrefab: (_, _) => delivery.Task);
            using var cts = new CancellationTokenSource();

            var opening = service.ShowAsync(1, ct: cts.Token);
            cts.Cancel();
            Assert.Catch<OperationCanceledException>(() => Await(opening, service));
            var lease = new CountingLease(FakePrefab("late"));
            delivery.TrySetResult(lease);

            Assert.AreEqual(1, lease.Releases);
            Assert.IsFalse(service.IsOpen(1));
        }

        [Test]
        [Category(TestCategory.Contract)]
        public void Close取消在途打开_等待者收类型化Canceled_页面从未登记()
        {
            var catalog = new FakeCatalog(); catalog.Add(1);
            var loader = new GateLoader();
            var service = Service(catalog, loader);

            var t = service.ShowAsync(1);
            Await(service.CloseAsync(1), service);            // 加载窗口期内关闭 = 权威取消

            var ex = Assert.Throws<UIOpenException>(() => Await(t, service, 2));
            Assert.AreEqual(UIOpenFailure.Canceled, ex.Reason);
            Assert.False(service.IsOpen(1), "被取消的打开从未登记为打开");
        }

        [Test]
        [Category(TestCategory.Contract)]
        public void 交付链内紧接Close_真关闭_不被在途登记吞掉()
        {
            var catalog = new FakeCatalog(); catalog.Add(1);
            var loader = new GateLoader();
            var service = Service(catalog, loader);

            UniTask? close = null;
            ShowThenClose(service, 1, t => close = t).Forget();   // 打开一交付就地关闭（同一调用栈）

            loader.Deliver(FakePrefab("p1"));
            for (int i = 0; i < 10 && close == null; i++) service.Tick(0.05f);
            Assert.IsTrue(close.HasValue, "打开交付后就地发起关闭（await 落点）");

            Await(close.Value, service);
            Assert.False(service.IsOpen(1), "关闭不得被在途登记吞掉（交付前已摘登记）");
        }

        /// <summary>await 打开的异步续体：await 落点即"打开刚交付"的同一调用栈——把产品面的
        /// "打开完成就地做后续操作（含关闭）"形状搬进测试。</summary>
        private static async UniTaskVoid ShowThenClose(UIService service, int id, Action<UniTask> then)
        {
            await service.ShowAsync(id);
            then(service.CloseAsync(id));
        }

        // ---- 类型化失败 ----

        [Test]
        [Category(TestCategory.Contract)]
        public void 加载失败_类型化LoadFailed_含location与根因_无残留()
        {
            var catalog = new FakeCatalog(); catalog.Add(1);
            var loader = new GateLoader();
            var service = Service(catalog, loader);
            var boom = new InvalidOperationException("资源损坏");

            var t = service.ShowAsync(1);
            loader.Fail(boom);

            var ex = Assert.Throws<UIOpenException>(() => Await(t, service, 2));
            Assert.AreEqual(UIOpenFailure.LoadFailed, ex.Reason);
            StringAssert.Contains("x1", ex.Message, "失败信息含 location（§4.3 诊断）");
            Assert.AreSame(boom, ex.InnerException, "根因保留");
            Assert.False(service.IsOpen(1));
        }

        // ---- 展示代次与展示作用域（§4.4）----

        [Test]
        [Category(TestCategory.Contract)]
        public void 重开创建新实例_旧代次核验失败()
        {
            var catalog = new FakeCatalog(); catalog.Add(1);
            var loader = new GateLoader();
            var service = Service(catalog, loader);

            var t1 = service.ShowAsync(1);
            loader.Deliver(FakePrefab("p1"));
            var f1 = Await(t1, service);
            int gen1 = f1.DisplayGeneration;
            Assert.True(f1.IsDisplayCurrent(gen1));
            Await(service.CloseAsync(1), service);

            var t2 = service.ShowAsync(1);
            loader.Deliver(FakePrefab("p1"));
            var f2 = Await(t2, service);
            Assert.AreNotSame(f1, f2);
            Assert.IsTrue(f1.Root == null, "关闭销毁旧实例");
            Assert.False(f1.IsDisplayCurrent(gen1), "旧代次核验失败——迟到回调不得写入（§4.3）");
            Assert.True(f2.IsDisplayCurrent(f2.DisplayGeneration));
            Await(service.CloseAsync(1), service);
        }

        [Test]
        [Category(TestCategory.Contract)]
        public void 展示作用域CTS_打开可用_关闭即取消()
        {
            var catalog = new FakeCatalog(); catalog.Add(1);
            var loader = new GateLoader();
            var service = Service(catalog, loader);

            var t = service.ShowAsync(1);
            loader.Deliver(FakePrefab("p1"));
            var form = Await(t, service);
            var token = form.DisplayToken;
            Assert.False(token.IsCancellationRequested, "展示期内令牌健康（页面内异步绑定它）");

            Await(service.CloseAsync(1), service);
            Assert.True(token.IsCancellationRequested, "关闭即取消——展示作用域在途异步级联终止（§4.4）");
        }

        // ---- Tick 重入安全（§4.3）----

        [Test]
        [Category(TestCategory.Contract)]
        public void Tick重入_OnUpdate内开新界面_快照迭代不炸()
        {
            var catalog = new FakeCatalog(); catalog.Add(1); catalog.Add(2);

            // 同步完成加载器（开界面全内联——重入窗口最真实）；svc 闭包在赋值后使用
            UIService svc = null;
            svc = new UIService(catalog,
                transitionStrategy: new MimicTransition(),
                logicResolver: info => info.Id == 1
                    ? new HookLogic(() => svc.ShowAsync(2).Forget())
                    : (IUIFormLogic)new RecordingLogic(),
                loadPrefab: (loc, ct) => UniTask.FromResult<IUIPrefabLease>(UIPrefabLeases.Unowned(FakePrefab("p" + loc))));
            var f1 = Await(svc.ShowAsync(1), svc);
            Assert.AreEqual(UIFormState.Active, f1.State);

            Assert.DoesNotThrow(() => svc.Tick(0.05f), "OnUpdate 内开新界面不得在枚举 _forms 时改集合");
            Assert.True(svc.IsOpen(2), "重入打开成功");
        }

        /// <summary>带一次性钩子的逻辑件（OnUpdate 触发）。</summary>
        private sealed class HookLogic : IUIFormLogic
        {
            private readonly Action _hook;
            private bool _fired;
            public HookLogic(Action hook) => _hook = hook;
            public void OnInit(UIForm form, IUIData data) { }
            public void OnShow(IUIData data) { }
            public void OnUpdate(float dt) { if (!_fired) { _fired = true; _hook(); } }
            public void OnPause() { }
            public void OnCover() { }
            public void OnReveal() { }
            public void OnHide() { }
        }

        // ---- 租约与关闭 ----

        private sealed class BlockingPop : IPopInterceptor
        {
            public bool Intercepts;
            public bool CanClose(UIForm form) => !Intercepts;
        }

        [Test]
        [Category(TestCategory.Contract)]
        public void 租约生命周期_打开期间持有_关闭释放_重开重新加载()
        {
            var catalog = new FakeCatalog(); catalog.Add(1);
            var loader = new GateLoader();
            var service = Service(catalog, loader);
            var lease = new CountingLease(FakePrefab("p1"));

            var t = service.ShowAsync(1);
            loader.Deliver(lease);
            Await(t, service);                                 // 打开
            Assert.AreEqual(0, lease.Releases, "打开期间持有租约（UI-05：不提前释放）");

            Await(service.CloseAsync(1), service);
            Assert.AreEqual(1, lease.Releases, "关闭销毁实例并释放租约");

            var t2 = service.ShowAsync(1);                     // 再开 = 全新实例 + 全新租约
            var lease2 = new CountingLease(FakePrefab("p1b"));
            loader.Deliver(lease2);
            Await(t2, service);
            Assert.AreEqual(2, loader.Calls, "销毁后的再开是一次全新加载（首次 + 再开 = 2 次）");
            Await(service.CloseAsync(1), service);
        }

        [Test]
        [Category(TestCategory.Contract)]
        public void 关闭其他页面_不释放仍打开页面的租约()
        {
            var catalog = new FakeCatalog(); catalog.Add(1); catalog.Add(2);
            var loader = new GateLoader();
            using var service = Service(catalog, loader);
            var first = new CountingLease(FakePrefab("p1"));
            var other = new CountingLease(FakePrefab("p2"));
            var opening = service.ShowAsync(1);
            loader.Deliver(first);
            Await(opening, service);
            opening = service.ShowAsync(2);
            loader.Deliver(other);
            Await(opening, service);

            Await(service.CloseAsync(2), service);
            Assert.AreEqual(1, other.Releases);
            Assert.AreEqual(0, first.Releases);
            Assert.IsTrue(service.IsOpen(1));
        }

        [Test]
        [Category(TestCategory.Contract)]
        public void Close_关闭时销毁_重复关闭按未打开失败()
        {
            var catalog = new FakeCatalog(); catalog.Add(1);
            using var service = SyncService(catalog);
            var form = Await(service.ShowAsync(1), service);

            Await(service.CloseAsync(1), service);
            Assert.IsTrue(form.Root == null);
            Assert.Throws<KeyNotFoundException>(() => Await(service.CloseAsync(1), service));
        }

        [Test]
        [Category(TestCategory.Contract)]
        public void 系统关闭_跳过出栈拦截与离场表现_OnHide仍执行()
        {
            var catalog = new FakeCatalog(); catalog.Add(1);
            var loader = new GateLoader();
            var logic = new RecordingLogic();
            var service = Service(catalog, loader, logic, pop: new BlockingPop { Intercepts = true });

            var t = service.ShowAsync(1);
            loader.Deliver(FakePrefab("p1"));
            Await(t, service);

            // 用户语义：被拦截
            Await(service.CloseAsync(1), service);
            Assert.True(service.IsOpen(1), "用户关闭被出栈拦截挡下");

            // 系统语义（ScopeExit）：跳过拦截、不播离场——OnHide 照常
            Await(service.CloseAsync(1, UIService.CloseReason.ScopeExit), service);
            Assert.False(service.IsOpen(1), "系统清理不受业务守卫阻挡（§4.4）");
            Assert.AreEqual(1, logic.OnHideCount, "OnHide 照常执行");
        }

        [Test]
        [Category(TestCategory.Contract)]
        public void Shutdown_全链释放_在途取消_租约归零_Root销毁_幂等()
        {
            var catalog = new FakeCatalog();
            catalog.Add(1); catalog.Add(2); catalog.Add(3);
            var loader = new GateLoader();
            var service = Service(catalog, loader);

            var lease1 = new CountingLease(FakePrefab("p1"));
            var t1 = service.ShowAsync(1);
            loader.Deliver(lease1);
            Await(t1, service);                                // 打开的

            var lease2 = new CountingLease(FakePrefab("p2"));
            var t2 = service.ShowAsync(2);
            loader.Deliver(lease2);
            Await(t2, service);
            Await(service.CloseAsync(2), service);

            var t3 = service.ShowAsync(3);                     // 在途加载（Shutdown 应取消）

            Await(service.ShutdownAsync(), service);

            var ex = Assert.Throws<UIOpenException>(() => Await(t3, service, 2));
            Assert.AreEqual(UIOpenFailure.Canceled, ex.Reason, "在途打开被 Shutdown 取消");
            Assert.AreEqual(1, lease1.Releases, "打开实例的租约归零");
            Assert.AreEqual(1, lease2.Releases, "已关闭实例的租约不重复释放");
            Assert.Throws<ObjectDisposedException>(() => service.ShowAsync(1).GetAwaiter().GetResult());

            Assert.DoesNotThrow(() => Await(service.ShutdownAsync(), service, 1), "幂等");
            Assert.IsNull(FindUiRoot(), "DDoL Root 已销毁");
        }

        private static GameObject FindUiRoot()
        {
            foreach (var go in UnityEngine.Object.FindObjectsOfType<GameObject>())
                if (go.name == "[UIRoot]") return go;
            return null;
        }

        // ---- U1-③：统一排序 / 容量拒绝 / 输入锁 / 转场取消复位（UI-09）----

        /// <summary>门控转场：入场挂起在 UTCS 上（测试控制转场窗口）；ct 取消时以 OCE 放行（复位契约）。</summary>
        private sealed class HoldTransition : ITransitionStrategy
        {
            public UIForm Captured;
            private readonly UniTaskCompletionSource _gate = new UniTaskCompletionSource();

            public UniTask PlayShow(UIForm form, CancellationToken ct)
            {
                Captured = form;
                ct.Register(() => _gate.TrySetCanceled(ct));
                return _gate.Task;
            }

            public UniTask PlayClose(UIForm form, CancellationToken ct) => UniTask.CompletedTask;
            public void Release() => _gate.TrySetResult();
        }

        private UIService SyncService(FakeCatalog catalog, ITransitionStrategy transition = null)
            => new UIService(catalog,
                transitionStrategy: transition ?? new MimicTransition(),
                logicResolver: _ => new RecordingLogic(),
                loadPrefab: (loc, ct) => UniTask.FromResult<IUIPrefabLease>(UIPrefabLeases.Unowned(FakePrefab("p" + loc))));

        [Test]
        [Category(TestCategory.Contract)]
        public void 排序统一_开序即深序_移除紧缩_BringToFront置顶()
        {
            var catalog = new FakeCatalog();
            catalog.Add(1); catalog.Add(2); catalog.Add(3);
            var service = SyncService(catalog);

            var f1 = Await(service.ShowAsync(1), service);
            var f2 = Await(service.ShowAsync(2), service);
            var f3 = Await(service.ShowAsync(3), service);
            int baseDepth = f1.Canvas.sortingOrder;                // Window 组基序
            Assert.AreEqual(baseDepth, f1.Canvas.sortingOrder, "开序即深序（§6.2 统一排序）");
            Assert.AreEqual(baseDepth + 1, f2.Canvas.sortingOrder);
            Assert.AreEqual(baseDepth + 2, f3.Canvas.sortingOrder);

            Await(service.CloseAsync(2), service);                  // 移除中位
            Assert.AreEqual(baseDepth + 1, f3.Canvas.sortingOrder, "移除后紧缩——不留洞、不复用旧 order");

            service.BringToFront(1);                                // 置顶
            Assert.AreEqual(baseDepth + 1, f1.Canvas.sortingOrder, "置顶后到组内最上");
            Assert.AreEqual(baseDepth, f3.Canvas.sortingOrder);
        }

        [Test]
        [Category(TestCategory.Contract)]
        public void 组容量不足_拒绝打开_不回卷复用order()
        {
            var catalog = new FakeCatalog();
            for (int i = 1; i <= UILayerGroup.DepthStride + 1; i++) catalog.Add(i);
            var service = SyncService(catalog);

            for (int i = 1; i <= UILayerGroup.DepthStride; i++)
                Await(service.ShowAsync(i), service);               // 每次打开经 Tick 驱动转场收尾

            var ex = Assert.Throws<UIOpenException>(() => Await(service.ShowAsync(UILayerGroup.DepthStride + 1), service));
            Assert.AreEqual(UIOpenFailure.Rejected, ex.Reason, "容量不足在创建/入栈之前拒绝（§6.2 废止回卷）");
        }

        [Test]
        [Category(TestCategory.Contract)]
        public void 转场输入锁_接受即锁interactable_blocksRaycasts全程不动_收尾按计算值恢复()
        {
            var catalog = new FakeCatalog(); catalog.Add(1);
            var hold = new HoldTransition();
            var service = SyncService(catalog, hold);

            var t = service.ShowAsync(1);
            Assert.IsNotNull(hold.Captured, "转场已开始");
            Assert.IsFalse(hold.Captured.CanvasGroup.interactable, "转场接受即锁（§6.3 不等策略开始）");
            Assert.IsTrue(hold.Captured.CanvasGroup.blocksRaycasts, "blocksRaycasts 全程不动——遮挡下层射线（§6.2 职责分离）");

            hold.Release();                                         // 策略正常完成
            var form = Await(t, service);
            Assert.IsTrue(form.CanvasGroup.interactable, "收尾按计算值恢复（非无条件 true）");
            Assert.IsTrue(form.CanvasGroup.blocksRaycasts);
            Await(service.CloseAsync(1), service);
        }

        private sealed class FailingShowLogic : IUIFormLogic
        {
            public int Initializes;
            public int Shows;
            public bool FailShow;

            public void OnInit(UIForm form, IUIData data) => Initializes++;
            public void OnShow(IUIData data)
            {
                Shows++;
                if (FailShow) throw new ApplicationException("show failure");
            }
            public void OnUpdate(float dt) { }
            public void OnPause() { }
            public void OnCover() { }
            public void OnReveal() { }
            public void OnHide() { }
        }

        [TestCase(false)]
        [TestCase(true)]
        public void FailedOnShowDestroysInstanceReleasesLeaseAndRetrySucceeds(bool reopen)
        {
            var catalog = new FakeCatalog(); catalog.Add(1);
            var loader = new GateLoader();
            var logic = new FailingShowLogic();
            using var service = new UIService(catalog, logicResolver: _ => logic, loadPrefab: loader.Loader);
            var prefab = FakePrefab("retry");
            if (reopen)
            {
                var first = service.ShowAsync(1);
                loader.Deliver(prefab);
                Await(first, service);
                Await(service.CloseAsync(1), service);
            }

            logic.FailShow = true;
            var failed = service.ShowAsync(1);
            var failedLease = new CountingLease(prefab);
            loader.Deliver(failedLease);
            var error = Assert.Throws<UIOpenException>(() => Await(failed, service));
            Assert.AreEqual(UIOpenFailure.InitFailed, error.Reason);
            Assert.IsFalse(service.IsOpen(1));
            Assert.AreEqual(1, failedLease.Releases);

            logic.FailShow = false;
            var retryLease = new CountingLease(prefab);
            var retry = service.ShowAsync(1);
            loader.Deliver(retryLease);
            Assert.IsTrue(Await(retry, service).Root != null);
            Assert.IsTrue(service.IsOpen(1));
            Assert.AreEqual(reopen ? 3 : 2, logic.Initializes);
            Assert.AreEqual(reopen ? 3 : 2, logic.Shows);
            service.Dispose();
            Assert.AreEqual(1, retryLease.Releases);
        }

        [TestCase("canvas")]
        [TestCase("group")]
        [TestCase("context")]
        public void OpenConstructionOrBindingFailureReturnsRootAndLeaseAndCanRetry(string failure)
        {
            var catalog = new FakeCatalog(); catalog.Add(1);
            var loader = new GateLoader();
            bool failBinding = failure == "context";
            var service = new UIService(catalog, loadPrefab: loader.Loader,
                pageContextProvider: _ => failBinding ? throw new ApplicationException("context failure") : null);
            var invalid = Scope.CreateGameObject("invalid-form", typeof(RectTransform));
            if (failure != "canvas") invalid.AddComponent<Canvas>();
            if (failure != "group") invalid.AddComponent<CanvasGroup>();
            var lease = new CountingLease(invalid);
            var opening = service.ShowAsync(1);
            loader.Deliver(lease);
            Assert.Catch<Exception>(() => Await(opening, service));
            Assert.AreEqual(1, lease.Releases);
            Assert.IsFalse(service.IsOpen(1));
            Assert.AreEqual(0, GameObject.Find("[UIRoot]").GetComponentsInChildren<Canvas>(true).Length);
            failBinding = false;
            var retry = service.ShowAsync(1);
            loader.Deliver(FakePrefab("valid-retry"));
            Assert.IsNotNull(Await(retry, service));
            service.Dispose();
        }

    }
}
