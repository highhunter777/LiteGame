using UnityEngine;
using UnityEngine.UI;
using LiteGame.HotFramework.UI.Anim;
using System;
using LiteGame.HotFramework.UI.Runtime;
using LiteGame.App.Contracts.Navigation;
using LiteGame.HotFramework.UI.Pages;

namespace LiteGame.Battle.ShootingRange.Presentation
{
    public sealed class Page_OfflineLogic : PageLogicBase
    {
        [SerializeField] private Button _onlineButton;
        [SerializeField] private Button _trainButton;

        public override void ValidateBindings(Action<string> reportMissing)
        {
            Required(_onlineButton, nameof(_onlineButton), reportMissing);
            Required(_trainButton, nameof(_trainButton), reportMissing);
        }

        protected override void OnShow(IUIData data)
        {
            var services = RequireContext<OfflinePageServices>();
            OnButtonClick(_trainButton, () => StartTraining(services));
            _onlineButton.gameObject.SetActive(services.HasOnline);
            if (services.HasOnline)
                OnButtonClick(_onlineButton, () => Replace(PageIds.Page_Login));
        }

        private void StartTraining(OfflinePageServices services)
        {
            int generation = Form.DisplayGeneration;
            if (services.TryStartTraining() && Form.IsDisplayCurrent(generation))
                UIFx.Pulse(_trainButton.targetGraphic);
        }
    }
}
