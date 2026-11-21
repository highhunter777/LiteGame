using System;
using System.Collections.Generic;
using System.Threading;
using Cysharp.Threading.Tasks;
using LiteFramework.Services.UI.Anim;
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
    [Category(TestCategory.Contract)]
    public sealed class UITransitionEditModeTests : UnityTestBase
    {
        private sealed class Catalog : IPageCatalog
        {
            public PageDefinition Get(int id) => new PageDefinition { Id = id, Layer = 1, Location = $"test:{id}" };
        }

        private sealed class RecordingStrategy : ITransitionStrategy
        {
            public readonly List<string> Calls = new List<string>();
            public Func<UIForm, CancellationToken, UniTask> Show;
            public Func<UIForm, CancellationToken, UniTask> Close;

            public UniTask PlayShow(UIForm form, CancellationToken ct)
            {
                Calls.Add($"show:{form.Id}");
                return Show?.Invoke(form, ct) ?? UniTask.CompletedTask;
            }

            public UniTask PlayClose(UIForm form, CancellationToken ct)
            {
                Calls.Add($"close:{form.Id}");
                return Close?.Invoke(form, ct) ?? UniTask.CompletedTask;
            }
        }

        private UIService CreateService(ITransitionStrategy strategy)
        {
            var prefab = Scope.CreateGameObject("page", typeof(RectTransform), typeof(Canvas), typeof(CanvasGroup));
            return new UIService(new Catalog(), transitionStrategy: strategy,
                loadPrefab: (_, _) => UniTask.FromResult<IUIPrefabLease>(UIPrefabLeases.Unowned(prefab)));
        }

        [Test]
        public void 导航_同帧三连点_首个执行_次个排队_第三拒绝()
        {
            var hold = new UniTaskCompletionSource();
            var strategy = new RecordingStrategy { Show = (form, _) => form.Id == 1 ? hold.Task : UniTask.CompletedTask };
            using var ui = CreateService(strategy);
            var nav = new UINavigationController(ui, queueCapacity: 1);

            var first = nav.GoAsync(1);
            var second = nav.GoAsync(2);
            var error = Assert.Throws<UIOpenException>(() => nav.GoAsync(3).GetAwaiter().GetResult());
            Assert.AreEqual(UIOpenFailure.Rejected, error.Reason);
            Assert.AreEqual(1, nav.QueuedCount);
            Assert.AreEqual(UniTaskStatus.Pending, second.Status);
            CollectionAssert.AreEqual(new[] { "show:1" }, strategy.Calls);

            hold.TrySetResult();
            Assert.AreEqual(1, first.GetAwaiter().GetResult().Id);
            Assert.AreEqual(2, second.GetAwaiter().GetResult().Id);
            CollectionAssert.AreEqual(new[] { "show:1", "show:2" }, strategy.Calls);
        }

        [Test]
        public void 导航_重复请求同一页_沿用打开实例且不重复播入场()
        {
            var hold = new UniTaskCompletionSource();
            var strategy = new RecordingStrategy { Show = (_, _) => hold.Task };
            using var ui = CreateService(strategy);
            var nav = new UINavigationController(ui);

            var first = nav.GoAsync(1);
            var second = nav.GoAsync(1);
            Assert.AreEqual(UniTaskStatus.Pending, second.Status);
            hold.TrySetResult();

            Assert.AreSame(first.GetAwaiter().GetResult(), second.GetAwaiter().GetResult());
            CollectionAssert.AreEqual(new[] { "show:1" }, strategy.Calls);
        }

        [Test]
        public void 导航_Replace_离场完成后才开始入场且各一次()
        {
            var hold = new UniTaskCompletionSource();
            var strategy = new RecordingStrategy { Close = (_, _) => hold.Task };
            using var ui = CreateService(strategy);
            var nav = new UINavigationController(ui);
            nav.GoAsync(1).GetAwaiter().GetResult();

            var replacement = nav.ReplaceAsync(2);
            CollectionAssert.AreEqual(new[] { "show:1", "close:1" }, strategy.Calls);
            Assert.IsFalse(ui.IsOpen(2));
            hold.TrySetResult();

            Assert.AreEqual(2, replacement.GetAwaiter().GetResult().Id);
            Assert.IsFalse(ui.IsOpen(1));
            CollectionAssert.AreEqual(new[] { "show:1", "close:1", "show:2" }, strategy.Calls);
        }

        [Test]
        public void 导航_Back_只播离场_关闭后发布事件()
        {
            var hold = new UniTaskCompletionSource();
            var strategy = new RecordingStrategy { Close = (_, _) => hold.Task };
            using var ui = CreateService(strategy);
            var nav = new UINavigationController(ui);
            var closed = new List<int>();
            ui.FormClosed += closed.Add;
            var form = nav.GoAsync(1).GetAwaiter().GetResult();
            strategy.Calls.Clear();

            var back = nav.BackAsync();
            Assert.IsEmpty(closed);
            Assert.IsFalse(form.CanvasGroup.interactable);
            Assert.IsTrue(form.CanvasGroup.blocksRaycasts);
            hold.TrySetResult();

            Assert.IsTrue(back.GetAwaiter().GetResult());
            Assert.IsFalse(ui.IsOpen(1));
            CollectionAssert.AreEqual(new[] { "close:1" }, strategy.Calls);
            CollectionAssert.AreEqual(new[] { 1 }, closed);
        }

        [Test]
        public void 转场_策略抛异常_恢复视觉与交互并正常交付()
        {
            var strategy = new RecordingStrategy
            {
                Show = (form, _) =>
                {
                    form.CanvasGroup.alpha = 0.25f;
                    throw new InvalidOperationException("bad transition");
                },
            };
            using var ui = CreateService(strategy);

            var form = ui.ShowAsync(1).GetAwaiter().GetResult();
            Assert.IsTrue(ui.IsOpen(1));
            Assert.IsTrue(form.CanvasGroup.interactable);
            Assert.IsTrue(form.CanvasGroup.blocksRaycasts);
            Assert.AreEqual(1f, form.CanvasGroup.alpha);
        }

        [Test]
        public void 真实策略_正常完成_视觉与交互恢复()
        {
            using var ui = CreateService(new FadeSlideTransition());
            var open = ui.ShowAsync(1);
            Assert.AreEqual(UniTaskStatus.Pending, open.Status);

            for (int i = 0; i < 40 && open.Status == UniTaskStatus.Pending; i++)
                DG.Tweening.DOTween.ManualUpdate(0.02f, 0.02f);

            Assert.AreEqual(UniTaskStatus.Succeeded, open.Status);
            var form = open.GetAwaiter().GetResult();
            Assert.AreEqual(1f, form.CanvasGroup.alpha, 0.01f);
            Assert.IsTrue(form.CanvasGroup.interactable);
        }

        [Test]
        public void 真实策略_入场中关闭_取消打开并销毁页面()
        {
            using var ui = CreateService(new FadeSlideTransition());
            var open = ui.ShowAsync(1);
            DG.Tweening.DOTween.ManualUpdate(0.05f, 0.05f);
            Assert.AreEqual(UniTaskStatus.Pending, open.Status);

            ui.CloseAsync(1, UIService.CloseReason.ScopeExit).GetAwaiter().GetResult();

            var error = Assert.Throws<UIOpenException>(() => open.GetAwaiter().GetResult());
            Assert.AreEqual(UIOpenFailure.Canceled, error.Reason);
            Assert.IsFalse(ui.IsOpen(1));
        }

        [Test]
        public void 关闭在途页_取消当前播放_迟到完成不解锁下一页()
        {
            var first = new UniTaskCompletionSource();
            var second = new UniTaskCompletionSource();
            var firstToken = CancellationToken.None;
            UIForm nextForm = null;
            var strategy = new RecordingStrategy
            {
                Show = (form, ct) =>
                {
                    if (form.Id == 1)
                    {
                        firstToken = ct;
                        return first.Task;
                    }
                    nextForm = form;
                    return second.Task;
                },
            };
            using var ui = CreateService(strategy);
            var opening = ui.ShowAsync(1);
            ui.CloseAsync(1).GetAwaiter().GetResult();
            var error = Assert.Throws<UIOpenException>(() => opening.GetAwaiter().GetResult());
            Assert.AreEqual(UIOpenFailure.Canceled, error.Reason);
            Assert.IsTrue(firstToken.IsCancellationRequested);

            var next = ui.ShowAsync(2);
            first.TrySetResult();
            Assert.AreEqual(UniTaskStatus.Pending, next.Status);
            Assert.IsFalse(nextForm.CanvasGroup.interactable);
            second.TrySetResult();
            Assert.IsTrue(next.GetAwaiter().GetResult().CanvasGroup.interactable);
        }
    }
}
