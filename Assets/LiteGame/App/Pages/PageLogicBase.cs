using System;
using Cysharp.Threading.Tasks;
using LiteFramework;
using LiteFramework.Services.UI.Bind.Index;
using LiteFramework.Services.UI.Form;
using LiteFramework.Services.UI.Navigation;
using LiteFramework.Services.UI.Service;
using LiteFramework.Core.Logging;
using LiteFramework.Adapters.Unity.Async;



namespace LiteGame.App.Pages
{
    /// <summary>
    /// 页面逻辑基类：UIBindBase ＋ 装配面（PageServices）＋ 关闭即统一解绑。
    /// 页面覆写 <c>OnPageHide</c>；<c>OnHide</c> 由本类封口，先跑页面收尾再统一解绑。
    /// </summary>
    public abstract class PageLogicBase : UIBindBase
    {

        /// <summary>页面装配面（未注入 = null；需要能力的页面在 OnShow 早退）。</summary>
        protected PageServices Services => Form?.PageContext as PageServices;

        protected TContext RequireContext<TContext>() where TContext : PageServices
            => Require(Form?.PageContext as TContext, typeof(TContext).Name);

        /// <summary>导航单写者。</summary>
        protected UINavigationController Nav => Require(Services?.Nav, "导航");

        /// <summary>关闭本页（经 UI 服务统一关闭路径；未装配 = no-op）。</summary>
        protected void CloseSelf()
        {
            UIService ui = Services?.UI;
            if (ui == null || Form == null || !ui.IsOpen(Form.Id)) return;
            ui.CloseAsync(Form.Id).ForgetLogged("PageLogic");
        }

        /// <summary>压栈打开（fire-and-forget；异常进日志）。</summary>
        protected void Go(int pageId, IUIData data = null) => Navigate(pageId, data, replace: false);

        /// <summary>替换打开（返回栈不残留）。</summary>
        protected void Replace(int pageId, IUIData data = null) => Navigate(pageId, data, replace: true);

        private void Navigate(int pageId, IUIData data, bool replace)
        {
            UINavigationController nav = Nav;
            UniTask<UIForm> task = replace ? nav.ReplaceAsync(pageId, data) : nav.GoAsync(pageId, data);
            UniTask<UIForm>.Awaiter awaiter = task.GetAwaiter();
            awaiter.OnCompleted(() =>
            {
                try { awaiter.GetResult(); }
                catch (Exception ex) { Log.Error("页面导航[" + pageId + "]:" + ex.Message, LogTag.UI); }
            });
        }

        /// <summary>关闭收尾（页面唯一覆写点；按钮/订阅/列表解绑由基类收口）。</summary>
        protected sealed override void OnHide()
        {
            try { OnPageHide(); }
            finally { Index.UnbindAll(); }
        }

        /// <summary>页面关闭回调（此时尚未解绑；只清自有状态）。</summary>
        protected virtual void OnPageHide() { }

        protected static T Require<T>(T value, string name) where T : class
            => value ?? throw new InvalidOperationException("页面未注入 PageServices（缺 " + name + "）");
    }
}
