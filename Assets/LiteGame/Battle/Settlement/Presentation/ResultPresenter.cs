using System;
using System.Collections.Generic;
using LiteGame.App.Contracts;
using LiteGame.HotFramework.UI.Mvp;
using LiteGame.HotFramework.UI.Runtime;

namespace LiteGame.Battle.Settlement.Presentation
{
    public interface IResultPageView : IUIPageView
    {
        event Action BackLobbyClicked;
        void ShowStaticHeaders();
        void ShowScoreboard(string reasonKey, int kills, int deaths, int rank);
        void ShowEmptyScoreboard();
        void RenderRankboard(IReadOnlyList<ResultPageData.Row> rows);
        void ClearRankboard();
    }

    /// <summary>结算页纯 C# Presenter。</summary>
    public sealed class ResultPresenter : PagePresenterBase<IResultPageView>
    {
        private readonly Action _returnToLobby;

        public ResultPresenter(Action returnToLobby)
        {
            _returnToLobby = returnToLobby ?? throw new ArgumentNullException(nameof(returnToLobby));
        }

        protected override void OnShow(IUIData data)
        {
            View.ShowStaticHeaders();
            View.BackLobbyClicked += OnBackLobby;
            TrackUnbind(() => View.BackLobbyClicked -= OnBackLobby);

            if (data is ResultPageData result && result.HasResult)
            {
                View.ShowScoreboard("UI.Result.Reason." + result.Reason, result.Kills, result.Deaths, result.Rank);
                View.RenderRankboard(result.Rows);
                return;
            }

            View.ShowEmptyScoreboard();
            View.RenderRankboard(null);
        }

        protected override void OnHide()
        {
            View.ClearRankboard();
        }

        private void OnBackLobby() => _returnToLobby();
    }
}
