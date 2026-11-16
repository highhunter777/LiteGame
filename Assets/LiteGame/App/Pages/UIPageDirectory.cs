using LiteGame.App.Pages.Generated;
using System.Collections.Generic;
using LiteFramework.Services.UI.Form;
using LiteFramework.Services.UI.Layer;

namespace LiteGame.App.Pages
{
    /// <summary>
    /// 页面目录生成物适配：目录本体 <see cref="UIPageCatalog"/>（`#uiform` 单源）。
    /// 通过 <see cref="IPageCatalog"/> 接入框架 UI，实例无状态。
    /// </summary>
    public sealed class UIPageDirectory : IPageCatalog
    {
        /// <summary>共享实例（目录是生成物、本类只做转发——无需每装配点各建一份）。</summary>
        public static readonly UIPageDirectory Instance = new UIPageDirectory();

        private UIPageDirectory() { }

        /// <summary>全部页面定义（按 Id 升序；注册表填充与预载按它逐行处理）。</summary>
        public IReadOnlyList<PageDefinition> All => UIPageCatalog.All;

        /// <inheritdoc />
        public PageDefinition Get(int id) => UIPageCatalog.Instance.Get(id);
    }
}
