using LiteGame.App.Contracts.Navigation;
using LiteFramework.Services.UI.Service;
using LiteFramework.Services.UI.Navigation;
using LiteGame.Business.Account.Login.Logic.Contracts;
using LiteGame.HotFramework.UI.Pages;
using System;
namespace LiteGame.Business.Account.Login.Presentation
{
    public sealed class LoginPageServices : PageServices
    {
        public LoginPageServices(UINavigationController nav, UIService ui, IAccountLogin account) : base(nav, ui)
        {
            Account = account ?? throw new ArgumentNullException(nameof(account));
        }
        public IAccountLogin Account { get; }

        public static void RegisterPage(Action<int, PageServices> bind, UINavigationController nav,
            UIService ui, IAccountLogin account)
        {
            if (bind == null) throw new ArgumentNullException(nameof(bind));
            bind(PageIds.Page_Login, new LoginPageServices(nav, ui, account));
        }
    }
}
