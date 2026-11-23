using System;
using LiteGame.HotFramework.UI.Navigation;
using LiteGame.HotFramework.UI.Service;
using LiteGame.App.Contracts.Navigation;
using LiteGame.HotFramework.UI.Pages;

namespace LiteGame.Battle.ShootingRange.Presentation
{
    public sealed class OfflinePageServices : PageServices
    {
        private readonly Func<bool> _tryStartTraining;

        public OfflinePageServices(UINavigationController nav, UIService ui, bool hasOnline,
            Func<bool> tryStartTraining) : base(nav, ui)
        {
            HasOnline = hasOnline;
            _tryStartTraining = tryStartTraining ?? throw new ArgumentNullException(nameof(tryStartTraining));
        }

        public bool HasOnline { get; }

        /// <summary>请求受理后，训练流程负责去重和切换期间的输入阻断。</summary>
        public bool TryStartTraining() => _tryStartTraining();

        public static void RegisterPage(Action<int, PageServices> bind, UINavigationController nav,
            UIService ui, bool hasOnline, Func<bool> tryStartTraining)
        {
            if (bind == null) throw new ArgumentNullException(nameof(bind));
            bind(PageIds.Page_Offline, new OfflinePageServices(nav, ui, hasOnline, tryStartTraining));
        }
    }
}
