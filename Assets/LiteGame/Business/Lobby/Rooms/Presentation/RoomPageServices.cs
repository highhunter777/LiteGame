using LiteGame.App.Contracts.BattleLifecycle;
using LiteFramework.Services.UI.Service;
using LiteFramework.Services.UI.Navigation;
using LiteGame.HotFramework.UI.Pages;
using System;
namespace LiteGame.Business.Lobby.Rooms.Presentation
{
    public sealed class RoomPageServices : PageServices
    {
        public RoomPageServices(UINavigationController nav, UIService ui, IBattleTerminator battleTerminator,
            IRoomWaitingSession waitingSession) : base(nav, ui)
        {
            BattleTerminator = battleTerminator ?? throw new ArgumentNullException(nameof(battleTerminator));
            WaitingSession = waitingSession ?? throw new ArgumentNullException(nameof(waitingSession));
        }
        public IBattleTerminator BattleTerminator { get; }
        public IRoomWaitingSession WaitingSession { get; }
    }
}
