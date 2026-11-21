using LiteGame.App.Contracts.BattleLifecycle;
using LiteFramework.Services.UI.Service;
using LiteFramework.Services.UI.Navigation;
using LiteGame.Account;
using LiteGame.App.Pages;
using LiteGame.Lobby;
using LiteGame.Settings;
using System;
namespace LiteGame.Settings.Presentation
{
    public sealed class SettingsPageServices : PageServices
    {
        private readonly Func<bool> _tryLeaveTraining;
        private readonly IBattleTerminator _battleTerminator;

        public SettingsPageServices(UINavigationController nav, UIService ui, ISettingsPagePort settings,
            AccountLogin account, IConfirmDialog confirm, IBattleTerminator battleTerminator,
            Func<bool> tryLeaveTraining = null) : base(nav, ui)
        {
            Settings = settings ?? throw new ArgumentNullException(nameof(settings));
            Account = account ?? throw new ArgumentNullException(nameof(account));
            Confirm = confirm ?? throw new ArgumentNullException(nameof(confirm));
            _battleTerminator = battleTerminator ?? throw new ArgumentNullException(nameof(battleTerminator));
            _tryLeaveTraining = tryLeaveTraining;
        }

        internal static void RegisterPage(Action<int, PageServices> bind, UINavigationController nav, UIService ui,
            ISettingsPagePort settings, AccountLogin account, IConfirmDialog confirm, IBattleTerminator battleTerminator,
            Func<bool> tryLeaveTraining)
        {
            if (bind == null) throw new ArgumentNullException(nameof(bind));
            bind(PageIds.Page_Settings,
                new SettingsPageServices(nav, ui, settings, account, confirm, battleTerminator, tryLeaveTraining));
            ui.RegisterModal(PageIds.Page_Settings);
        }

        public ISettingsPagePort Settings { get; }
        public AccountLogin Account { get; }
        public IConfirmDialog Confirm { get; }

        public void LeaveMatch()
        {
            if (_tryLeaveTraining?.Invoke() != true) _battleTerminator.LeaveMatch();
        }
    }
}
