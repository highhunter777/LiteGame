using LiteGame.Lobby.RoomFlow;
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
        public RoomPageServices(UINavigationController nav, UIService ui, IRoomFlow rooms, IRoomView room) : base(nav, ui)
        {
            Rooms = rooms ?? throw new ArgumentNullException(nameof(rooms));
            Room = room ?? throw new ArgumentNullException(nameof(room));
        }
        public IRoomFlow Rooms { get; }
        public IRoomView Room { get; }
    }
}
