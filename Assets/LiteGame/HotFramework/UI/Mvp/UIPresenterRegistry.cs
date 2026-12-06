using System;
using System.Collections.Generic;

namespace LiteGame.HotFramework.UI.Mvp
{
    /// <summary>
    /// 强类型页面 Presenter 注册表：由组合根按页面 ID 登记强类型工厂。
    /// </summary>
    public sealed class UIPresenterRegistry
    {
        private readonly Dictionary<int, Func<IUIPageView, IUIPagePresenter>> _factories =
            new Dictionary<int, Func<IUIPageView, IUIPagePresenter>>(16);

        public void Register<TView>(int pageId, Func<TView, IUIPagePresenter> factory)
            where TView : class, IUIPageView
        {
            if (factory == null) throw new ArgumentNullException(nameof(factory));
            _factories[pageId] = view =>
            {
                if (view is not TView typed)
                    throw new InvalidOperationException(
                        $"页面[{pageId}] 视图类型不匹配：期望 {typeof(TView).Name}，实际为 {view?.GetType().Name ?? "null"}");
                return factory(typed) ?? throw new InvalidOperationException($"页面[{pageId}] Presenter 工厂返回了 null");
            };
        }

        public bool Contains(int pageId) => _factories.ContainsKey(pageId);

        public bool TryCreate(int pageId, IUIPageView view, out IUIPagePresenter presenter)
        {
            if (_factories.TryGetValue(pageId, out Func<IUIPageView, IUIPagePresenter> factory))
            {
                presenter = factory(view);
                return true;
            }
            presenter = null;
            return false;
        }
    }
}
