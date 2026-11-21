using LiteGame.Battle.Map;
using LiteFramework.Services.UI.Service;
using LiteFramework.Services.UI.Navigation;
using LiteGame.App.Pages;
using LiteGame.Battle.Session.Room;
using LiteGame.Lobby;
using LiteGame.App.Contracts.BattleLifecycle;
using System;
namespace LiteGame.Lobby.Presentation
{
    public sealed class LobbyPageServices : PageServices
    {
        public LobbyPageServices(UINavigationController nav, UIService ui, ILobbySession meta, IMapProvider maps) : base(nav, ui)
        {
            Meta = meta ?? throw new ArgumentNullException(nameof(meta));
            Maps = maps ?? throw new ArgumentNullException(nameof(maps));
        }
        public ILobbySession Meta { get; }
        public IMapProvider Maps { get; }

        internal static void RegisterPages(Action<int, PageServices> bind, UINavigationController nav,
            UIService ui, ILobbySession lobby, IMapProvider maps, IBattleTerminator battleTerminator, IRoomView room)
        {
            if (bind == null) throw new ArgumentNullException(nameof(bind));
            bind(PageIds.Page_Lobby, new LobbyPageServices(nav, ui, lobby, maps));
            bind(PageIds.Page_Records, new RecordsPageServices(nav, ui, lobby));
            bind(PageIds.Page_Room, new RoomPageServices(nav, ui, battleTerminator, room));
        }
    }
}
