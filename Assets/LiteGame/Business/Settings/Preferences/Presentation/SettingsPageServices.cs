using LiteGame.App.Contracts.Navigation;
using LiteGame.App.Contracts.BattleLifecycle;
using LiteFramework.Services.UI.Service;
using LiteFramework.Services.UI.Navigation;
using LiteGame.Business.Account.Login.Logic.Contracts;
using LiteGame.HotFramework.UI.Pages;
using LiteGame.Business.Settings.Preferences.Logic.Contracts;
using System;
namespace LiteGame.Business.Settings.Preferences.Presentation
{
    public sealed class SettingsPageServices : PageServices
    {
        private readonly IBattleTerminator _battleTerminator;

        public SettingsPageServices(UINavigationController nav, UIService ui, ISettingsPagePort settings,
            IAccountLogin account, IConfirmDialog confirm, IBattleTerminator battleTerminator) : base(nav, ui)
        {
            Settings = settings ?? throw new ArgumentNullException(nameof(settings));
            Account = account ?? throw new ArgumentNullException(nameof(account));
            Confirm = confirm ?? throw new ArgumentNullException(nameof(confirm));
            _battleTerminator = battleTerminator ?? throw new ArgumentNullException(nameof(battleTerminator));
        }

        public static void RegisterPage(Action<int, PageServices> bind, UINavigationController nav, UIService ui,
            ISettingsPagePort settings, IAccountLogin account, IConfirmDialog confirm, IBattleTerminator battleTerminator)
        {
            if (bind == null) throw new ArgumentNullException(nameof(bind));
            bind(PageIds.Page_Settings,
                new SettingsPageServices(nav, ui, settings, account, confirm, battleTerminator));
            ui.RegisterModal(PageIds.Page_Settings);
        }

        public ISettingsPagePort Settings { get; }
        public IAccountLogin Account { get; }
        public IConfirmDialog Confirm { get; }

        public void LeaveMatch() => _battleTerminator.LeaveMatch();
    }
}
