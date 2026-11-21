using LiteGame.App.Contracts.BattleLifecycle;
using LiteFramework.Services.UI.Service;
using LiteFramework.Services.UI.Navigation;
using LiteGame.App.Pages;
using LiteGame.Battle.Session.Room;
using LiteGame.Lobby;
using System;
namespace LiteGame.Lobby.Presentation
{
    public sealed class RoomPageServices : PageServices
    {
        public RoomPageServices(UINavigationController nav, UIService ui, IBattleTerminator battleTerminator,
            IRoomView room) : base(nav, ui)
        {
            BattleTerminator = battleTerminator ?? throw new ArgumentNullException(nameof(battleTerminator));
            Room = room ?? throw new ArgumentNullException(nameof(room));
        }
        public IBattleTerminator BattleTerminator { get; }
        public IRoomView Room { get; }
    }
}
