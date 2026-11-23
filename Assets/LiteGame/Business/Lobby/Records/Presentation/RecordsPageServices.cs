using LiteFramework.Services.UI.Service;
using LiteFramework.Services.UI.Navigation;
using LiteGame.HotFramework.UI.Pages;
using LiteGame.Business.Lobby.Records.Logic.Contracts;
using System;

namespace LiteGame.Business.Lobby.Records.Presentation
{
    public sealed class RecordsPageServices : PageServices
    {
        public RecordsPageServices(UINavigationController nav, UIService ui, IRecordsQuery records) : base(nav, ui)
        {
            Records = records ?? throw new ArgumentNullException(nameof(records));
        }

        public IRecordsQuery Records { get; }
    }
}
