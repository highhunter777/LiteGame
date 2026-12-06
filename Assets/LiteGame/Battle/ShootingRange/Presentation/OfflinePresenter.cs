using System;
using LiteGame.App.Contracts;
using LiteGame.HotFramework.UI.Mvp;
using LiteGame.HotFramework.UI.Runtime;

namespace LiteGame.Battle.ShootingRange.Presentation
{
    public interface IOfflinePageView : IUIPageView
    {
        event Action TrainClicked;
        event Action OnlineClicked;
        void SetOnlineVisible(bool visible);
        void PlayTrainPulse();
    }

    /// <summary>离线菜单页纯 C# Presenter。</summary>
    public sealed class OfflinePresenter : PagePresenterBase<IOfflinePageView>
    {
        private readonly bool _hasOnline;
        private readonly Func<bool> _tryStartTraining;

        public OfflinePresenter(bool hasOnline, Func<bool> tryStartTraining)
        {
            _hasOnline = hasOnline;
            _tryStartTraining = tryStartTraining ?? throw new ArgumentNullException(nameof(tryStartTraining));
        }

        protected override void OnShow(IUIData data)
        {
            View.SetOnlineVisible(_hasOnline);
            View.TrainClicked += OnTrainClicked;
            if (_hasOnline) View.OnlineClicked += OnOnlineClicked;
            TrackUnbind(() =>
            {
                View.TrainClicked -= OnTrainClicked;
                if (_hasOnline) View.OnlineClicked -= OnOnlineClicked;
            });
        }

        private void OnTrainClicked()
        {
            int generation = DisplayGeneration;
            if (_tryStartTraining() && IsDisplayCurrent(generation))
                View.PlayTrainPulse();
        }

        private void OnOnlineClicked() => Replace(PageIds.Page_Login);
    }
}
