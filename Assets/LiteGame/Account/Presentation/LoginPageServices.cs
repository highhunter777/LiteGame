using LiteFramework.Services.UI.Service;
using LiteFramework.Services.UI.Navigation;
using LiteGame.Account;
using LiteGame.App.Pages;
using System;
namespace LiteGame.Account.Presentation
{
    public sealed class LoginPageServices : PageServices
    {
        public LoginPageServices(UINavigationController nav, UIService ui, AccountLogin account) : base(nav, ui)
        {
            Account = account ?? throw new ArgumentNullException(nameof(account));
        }
        public AccountLogin Account { get; }

        internal static void RegisterPage(Action<int, PageServices> bind, UINavigationController nav,
            UIService ui, AccountLogin account)
        {
            if (bind == null) throw new ArgumentNullException(nameof(bind));
            bind(PageIds.Page_Login, new LoginPageServices(nav, ui, account));
        }
    }
}
