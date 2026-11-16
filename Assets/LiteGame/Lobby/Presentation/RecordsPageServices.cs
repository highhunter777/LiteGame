using LiteFramework.Services.UI.Service;
using LiteFramework.Services.UI.Navigation;
using LiteGame.App.Pages;
using LiteGame.Lobby;
using System;
namespace LiteGame.Lobby.Presentation
{
    public sealed class RecordsPageServices : PageServices
    {
        public RecordsPageServices(UINavigationController nav, UIService ui, ILobbySession meta) : base(nav, ui)
        {
            Meta = meta ?? throw new ArgumentNullException(nameof(meta));
        }
        public ILobbySession Meta { get; }
    }
}
