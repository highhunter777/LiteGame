using System;
using LiteGame.HotFramework.UI.Anim;
using LiteGame.HotFramework.UI.Mvp;
using UnityEngine;
using UnityEngine.UI;

namespace LiteGame.Battle.ShootingRange.Presentation
{
    /// <summary>离线菜单页纯 View。</summary>
    public sealed class Page_OfflineView : PageViewBase, IOfflinePageView
    {
        [SerializeField] private Button _onlineButton;
        [SerializeField] private Button _trainButton;

        private UIFxHandle _pulseHandle;

        public event Action TrainClicked;
        public event Action OnlineClicked;

        public override void ValidateBindings(Action<string> reportMissing)
        {
            Required(_onlineButton, nameof(_onlineButton), reportMissing);
            Required(_trainButton, nameof(_trainButton), reportMissing);
        }

        protected override void OnBindView()
        {
            Listen(_trainButton.onClick, () => TrainClicked?.Invoke());
            Listen(_onlineButton.onClick, () => OnlineClicked?.Invoke());
        }

        protected override void OnUnbindView()
        {
            _pulseHandle?.Stop(complete: true);
            _pulseHandle = null;
        }

        public void SetOnlineVisible(bool visible) => _onlineButton.gameObject.SetActive(visible);

        public void PlayTrainPulse()
        {
            if (_trainButton == null) return;
            _pulseHandle?.Stop(complete: true);
            _pulseHandle = UIFx.Pulse(_trainButton.targetGraphic);
        }
    }
}
