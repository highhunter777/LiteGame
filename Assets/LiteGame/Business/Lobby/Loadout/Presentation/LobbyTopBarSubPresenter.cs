using System;
using LiteGame.App.Contracts;
using LiteGame.HotFramework.UI.Mvp;

namespace LiteGame.Business.Lobby.Loadout.Presentation
{
    /// <summary>大厅域公共顶栏视图事件契约（大厅 / 背包 / 战绩页共用）。</summary>
    public interface ILobbyTopBarView
    {
        event Action<int> TopNavRequested;
        event Action BackRequested;
    }

    /// <summary>
    /// 大厅域公共顶栏子 Presenter：统一处理大厅、背包、战绩页的顶栏页签切换与返回导航策略。
    /// </summary>
    public sealed class LobbyTopBarSubPresenter : SubPresenterBase<ILobbyTopBarView>
    {
        private readonly int _currentPageId;

        public LobbyTopBarSubPresenter(int currentPageId, ILobbyTopBarView view) : base(view)
        {
            _currentPageId = currentPageId;
        }

        protected override void OnShow()
        {
            SubView.TopNavRequested += OnTopNav;
            SubView.BackRequested += OnBack;
            TrackUnbind(() =>
            {
                SubView.TopNavRequested -= OnTopNav;
                SubView.BackRequested -= OnBack;
            });
        }

        private void OnBack() => CloseSelf();

        private void OnTopNav(int targetPageId)
        {
            if (targetPageId == 0 || targetPageId == _currentPageId) return;

            if (targetPageId == PageIds.Page_Lobby)
            {
                CloseSelf();
                return;
            }

            if (_currentPageId == PageIds.Page_Lobby || targetPageId == PageIds.Page_Settings)
            {
                Go(targetPageId);
                return;
            }

            Replace(targetPageId);
        }
    }
}
