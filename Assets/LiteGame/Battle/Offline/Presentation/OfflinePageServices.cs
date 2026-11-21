using System;
using LiteFramework.Services.UI.Navigation;
using LiteFramework.Services.UI.Service;
using LiteGame.App.Pages;

namespace LiteGame.Battle.Offline.Presentation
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

        internal static void RegisterPage(Action<int, PageServices> bind, UINavigationController nav,
            UIService ui, bool hasOnline, Func<bool> tryStartTraining)
        {
            if (bind == null) throw new ArgumentNullException(nameof(bind));
            bind(PageIds.Page_Offline, new OfflinePageServices(nav, ui, hasOnline, tryStartTraining));
        }
    }
}
