using LiteGame.App.Contracts.Navigation;
using System.Collections.Generic;
using LiteFramework.Services.UI.Service;
using LiteFramework.Services.UI.Navigation;
using LiteGame.HotFramework.UI.Pages;
using LiteGame.Business.Lobby.Rooms.Logic.Contracts;
using LiteGame.App.Contracts.BattleLifecycle;
using System;
namespace LiteGame.Business.Lobby.Rooms.Presentation
{
    public sealed class LobbyPageServices : PageServices
    {
        public LobbyPageServices(UINavigationController nav, UIService ui, ILobbySession meta,
            Func<IReadOnlyList<LobbyMapOption>> maps) : base(nav, ui)
        {
            Meta = meta ?? throw new ArgumentNullException(nameof(meta));
            Maps = maps ?? throw new ArgumentNullException(nameof(maps));
        }
        public ILobbySession Meta { get; }
        public Func<IReadOnlyList<LobbyMapOption>> Maps { get; }

        public static void RegisterPages(Action<int, PageServices> bind, UINavigationController nav,
            UIService ui, ILobbySession lobby, Func<IReadOnlyList<LobbyMapOption>> maps, IBattleTerminator battleTerminator,
            IRoomWaitingSession waitingSession)
        {
            if (bind == null) throw new ArgumentNullException(nameof(bind));
            bind(PageIds.Page_Lobby, new LobbyPageServices(nav, ui, lobby, maps));
            bind(PageIds.Page_Room, new RoomPageServices(nav, ui, battleTerminator, waitingSession));
        }
    }
}
