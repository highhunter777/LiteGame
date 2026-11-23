using System;
using System.Collections;
using System.Collections.Generic;
using System.Threading;
using Cysharp.Threading.Tasks;
using LiteGame;
using LiteFramework.Services.UI.Form;
using LiteFramework.Services.UI.Layer;
using LiteFramework.Services.UI.Navigation;
using LiteFramework.Services.UI.Service;
using LiteFramework.Services.UI.Transition;
using LiteTesting;
using LiteTesting.Unity;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using LiteFramework;

namespace LiteGame.Tests.UI.PlayMode
{
    /// <summary>
    /// 导航真资源段 PlayMode 用例（§6.1 Go/Back 三操作的真链路 + §6.3 输入锁"接受转场即生效、恢复为协调者计算值"）。
    /// </summary>
    [Category(TestCategory.Contract)]
    public sealed class NavigationPlayModeTests
    {
        private const int PageMain = 9001;
        private const int PageA = 10;
        // **层级语义**：前进页 A 必须与底页 Main **跨层**（1 vs 0）—— Go 的"覆盖栈语义"（旧页保留转 Covered）只在跨层成立；若配成同层全屏， UIService 按组内契约"复用_同组已有全屏_判定Replace"关闭底页。

        private sealed class StaticCatalog : IPageCatalog
        {
            private readonly PageDefinition[] _rows;
            public StaticCatalog(PageDefinition[] rows) => _rows = rows;
            public PageDefinition Get(int id)
            {
                foreach (var row in _rows) if (row.Id == id) return row;
                throw new KeyNotFoundException($"StaticCatalog 无行:{id}");
            }
        }

        private sealed class CountingLease : IUIPrefabLease
        {
            public static int Acquired, Released;
            private readonly LiteFramework.Services.Content.Loading.AssetLease<GameObject> _lease;
            public CountingLease(LiteFramework.Services.Content.Loading.AssetLease<GameObject> lease) { _lease = lease; Acquired++; }
            public GameObject Prefab => _lease.Asset;
            public void Release() { _lease.Dispose(); Released++; }
        }

        /// <summary>观测转场（输入锁用例）：策略执行第一帧记录两页的 interactable/blocksRaycasts，
        /// 指定观察页被门住直到放行——窗口确定性（锁时序断言不靠碰运气）。非观察页即时完成。</summary>
        private sealed class ObservingTransition : ITransitionStrategy
        {
            public readonly List<string> Observations = new List<string>();
            public int GateFormId = -1;
            private UniTaskCompletionSource<bool> _gate;
            public CancellationToken ShowToken { get; private set; }
            public UIForm HeldForm { get; private set; }

            public UniTask PlayShow(UIForm form, CancellationToken ct)
            {
                Record("show", form);
                if (form.Id == GateFormId)
                {
                    HeldForm = form;
                    ShowToken = ct;
                }
                return GateAsync(form);
            }

            public UniTask PlayClose(UIForm form, CancellationToken ct)
            {
                Record("close", form);
                return GateAsync(form);
            }

            private void Record(string phase, UIForm form)
            {
                var cg = form.CanvasGroup;
                Observations.Add($"{phase}:{form.Id}:interactable={cg.interactable}:blocksRaycasts={cg.blocksRaycasts}");
            }

            private UniTask GateAsync(UIForm form)
                => form.Id == GateFormId && _gate != null ? _gate.Task : UniTask.CompletedTask;

            public void HoldNext(int formId)
            {
                GateFormId = formId;
                _gate = new UniTaskCompletionSource<bool>();
            }

            public void Release() => _gate?.TrySetResult(true);

            public Action CaptureRelease()
            {
                var gate = _gate;
                return () => gate?.TrySetResult(true);
            }
        }

        private PlayModeTestScope _scope;
        private UIService _ui;
        private UINavigationController _nav;
        private ObservingTransition _transition;

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            _scope = new PlayModeTestScope(nameof(NavigationPlayModeTests));
            CountingLease.Acquired = 0;
            CountingLease.Released = 0;

            if (TestContent.Content?.IsInitialized != true)
            {
                var init = TestContent.InitAsync();
                yield return WaitUniTask(init, 60f);
                Assert.IsFalse(init.Status == UniTaskStatus.Pending, "资源包初始化超时（60s）");
            }

            _transition = new ObservingTransition();
            _ui = new UIService(
                new StaticCatalog(new[]
                {
                    new PageDefinition { Id = PageMain, Layer = 0, FullScreen = true,
                         Location = "Assets/LiteGame/Business/Account/Login/Content/Page_Login.prefab" },
                    new PageDefinition { Id = PageA, Layer = 1, FullScreen = true,
                         Location = "Assets/ShareResource/UI/Screens/Tmp_Dialog.prefab" },
                }),
                transitionStrategy: _transition,
                logicResolver: _ => null,   // 导航用例不依赖页面回调（逻辑探针只服务生命周期用例）
                loadPrefab: LoadRealPrefabAsync);
            _nav = new UINavigationController(_ui);

            var host = _scope.CreateGameObject("PlayModeHost");
            PlayModeTicker.Attach(host, _ui.Tick);
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            if (_ui != null)
            {
                var shutdown = _ui.ShutdownAsync();
                yield return WaitUniTask(shutdown, 20f);
                _ui = null;
                Assert.AreEqual(CountingLease.Acquired, CountingLease.Released, "UI 关停必须归还已获取的真实租约");
            }
            yield return _scope.DisposeAsync();
        }

        // ---- 用例 ----

        [UnityTest]
        public IEnumerator 导航_Go前进Back返回_下层保留_关闭后重建()
        {
            var goMain = _nav.GoAsync(PageMain);
            yield return WaitUniTask(goMain, 20f);
            var main = goMain.GetAwaiter().GetResult();
            Assert.IsTrue(_ui.IsOpen(PageMain), "底页打开");

            var goA = _nav.GoAsync(PageA);                 // Go 前进：新页覆盖，旧页保留（§6.1）
            yield return WaitUniTask(goA, 20f);
            Assert.IsTrue(_ui.IsOpen(PageA), "前进页打开");
            Assert.IsTrue(_ui.IsOpen(PageMain), "Go 不关下层（覆盖栈语义——区别于 Replace）");

            var backTop = _nav.BackAsync();                // Back 关闭顶页（异步任务须等终态再取结果）
            yield return WaitUniTask(backTop, 20f);
            Assert.IsTrue(ResultOf(backTop), "Back 提交关闭");
            Assert.IsFalse(_ui.IsOpen(PageA), "Back 关闭顶页");
            Assert.IsTrue(_ui.IsOpen(PageMain), "Back 返回后下层仍在");

            var backToBottom = _nav.BackAsync();
            yield return WaitUniTask(backToBottom, 20f);
            Assert.IsFalse(_ui.IsOpen(PageMain), "Back 到底：底页关闭");

            Assert.AreEqual(2, CountingLease.Released, "两次 Back 都释放对应页面的租约");
            int acquiredBeforeReopen = CountingLease.Acquired;
            var reopen = _nav.GoAsync(PageMain);
            yield return WaitUniTask(reopen, 20f);
            Assert.AreNotSame(main, reopen.GetAwaiter().GetResult(), "关闭后重新创建页面");
            Assert.AreEqual(acquiredBeforeReopen + 1, CountingLease.Acquired, "重开获取新租约");
        }

        [UnityTest]
        public IEnumerator 转场超时_取消播放并恢复输入_迟到完成不影响下次导航()
        {
            _transition.HoldNext(PageMain);
            var first = _nav.GoAsync(PageMain);
            yield return WaitUniTask(first, 10f);
            Assert.AreEqual(UniTaskStatus.Succeeded, first.Status);
            Assert.IsTrue(_transition.ShowToken.IsCancellationRequested, "播放超时送达取消令牌");
            var main = first.GetAwaiter().GetResult();
            Assert.IsTrue(main.CanvasGroup.interactable);
            Assert.IsTrue(main.CanvasGroup.blocksRaycasts);
            Assert.AreEqual(1f, main.CanvasGroup.alpha);

            Action completeLate = _transition.CaptureRelease();
            _transition.HoldNext(PageA);
            var second = _nav.GoAsync(PageA);
            float deadline = Time.realtimeSinceStartup + 10f;
            while (_transition.HeldForm?.Id != PageA && Time.realtimeSinceStartup < deadline)
                yield return null;
            Assert.AreEqual(PageA, _transition.HeldForm?.Id);
            completeLate();
            Assert.AreEqual(UniTaskStatus.Pending, second.Status);
            Assert.IsFalse(_transition.HeldForm.CanvasGroup.interactable);
            _transition.Release();
            yield return WaitUniTask(second, 10f);
            Assert.AreEqual(UniTaskStatus.Succeeded, second.Status);
            Assert.IsTrue(second.GetAwaiter().GetResult().CanvasGroup.interactable);
        }

        [UnityTest]
        public IEnumerator 转场输入锁_接受即锁_完成按协调者恢复且全程遮挡()
        {
            _transition.HoldNext(PageMain);              // 观察页的转场被门住——锁时序窗口确定性

            var go = _nav.GoAsync(PageMain);
            yield return null;                            // 走一帧：转场阶段 OnEnter（接受即锁）→ 策略开始

            // 锁在**接受转场时**生效（阶段 OnEnter），不等策略完成——观测点在策略第一帧
            Assert.GreaterOrEqual(_transition.Observations.Count, 1, "转场策略已开始（观测点已记录）");
            Assert.IsTrue(_transition.Observations[0].Contains("interactable=False"),
                $"转场中必须锁 interactable（§6.3 接受即锁）——观测：{_transition.Observations[0]}");
            Assert.IsTrue(_transition.Observations[0].Contains("blocksRaycasts=True"),
                "职责分离：转场锁只锁 interactable，blocksRaycasts 全程保持遮挡（U1-③）");

            _transition.Release();                       // 放行转场
            yield return WaitUniTask(go, 20f);

            var form = go.GetAwaiter().GetResult();
            Assert.IsTrue(form.CanvasGroup.interactable, "转场完成按协调者恢复交互（不无条件写 true——本页无暂停/模态即开）");
            Assert.IsTrue(form.CanvasGroup.blocksRaycasts, "完成态可命中");
        }

        // ---- 辅助（口径同 CSharpPagePlayModeTests，此处走真实 PlayerLoop）----

        private static bool ResultOf(UniTask<bool> task)
        {
            Assert.AreNotEqual(UniTaskStatus.Pending, task.Status, "Bool 任务未完成——用例时序有误");
            return task.GetAwaiter().GetResult();
        }

        private static async UniTask<IUIPrefabLease> LoadRealPrefabAsync(string location, CancellationToken ct)
        {
            await UniTask.Yield(ct);
            var lease = await TestContent.Content.AcquireAsync<GameObject>(location, ct: ct);
            return new CountingLease(lease);
        }

        private static IEnumerator WaitUniTask(UniTask task, float timeoutSeconds)
        {
            float deadline = Time.realtimeSinceStartup + timeoutSeconds;
            while (task.Status == UniTaskStatus.Pending && Time.realtimeSinceStartup < deadline)
                yield return null;
        }

        private static IEnumerator WaitUniTask<T>(UniTask<T> task, float timeoutSeconds)
        {
            float deadline = Time.realtimeSinceStartup + timeoutSeconds;
            while (task.Status == UniTaskStatus.Pending && Time.realtimeSinceStartup < deadline)
                yield return null;
        }
    }
}
