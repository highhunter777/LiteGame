using System;
using LiteFramework.Services.UI.Navigation;
using LiteFramework.Services.UI.Service;
namespace LiteGame.HotFramework.UI.Pages
{
    /// <summary>页面共同导航能力；业务上下文在所属功能内定义。</summary>
    public class PageServices
    {
        public PageServices(UINavigationController nav, UIService ui)
        { Nav = nav ?? throw new ArgumentNullException(nameof(nav)); UI = ui ?? throw new ArgumentNullException(nameof(ui)); }
        public UINavigationController Nav { get; }
        public UIService UI { get; }
    }
}
