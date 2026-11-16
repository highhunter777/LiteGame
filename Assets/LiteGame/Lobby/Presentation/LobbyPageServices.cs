using LiteGame.Battle.Map;
using LiteFramework.Services.UI.Service;
using LiteFramework.Services.UI.Navigation;
using LiteGame.App.Pages;
using LiteGame.Lobby;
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
    }
}
