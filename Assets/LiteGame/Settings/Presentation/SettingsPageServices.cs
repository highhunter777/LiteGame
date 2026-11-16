using LiteGame.Lobby.RoomFlow;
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
        public SettingsPageServices(UINavigationController nav, UIService ui, ISettingsPagePort settings, AccountLogin account, IConfirmDialog confirm, IRoomFlow rooms) : base(nav, ui)
        {
            Settings = settings ?? throw new ArgumentNullException(nameof(settings));
            Account = account ?? throw new ArgumentNullException(nameof(account));
            Confirm = confirm ?? throw new ArgumentNullException(nameof(confirm));
            Rooms = rooms ?? throw new ArgumentNullException(nameof(rooms));
        }
        public ISettingsPagePort Settings { get; }
        public AccountLogin Account { get; }
        public IConfirmDialog Confirm { get; }
        public IRoomFlow Rooms { get; }
    }
}
