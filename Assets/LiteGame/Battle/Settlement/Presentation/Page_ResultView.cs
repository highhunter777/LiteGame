using System;
using System.Collections.Generic;
using System.Globalization;
using LiteGame.HotFramework.UI.Mvp;
using LiteGame.HotFramework.UI.Widgets;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace LiteGame.Battle.Settlement.Presentation
{
    /// <summary>结算页纯 View：控件绑定、返回信号转发与受控渲染。</summary>
    public sealed class Page_ResultView : PageViewBase, IResultPageView
    {
        [SerializeField] private Button _backLobbyButton;
        [SerializeField] private RectTransform _scoreboardContainer;
        [SerializeField] private TMP_Text _backLobbyText;
        [SerializeField] private TMP_Text _deathCountText;
        [SerializeField] private TMP_Text _headerDeathsText;
        [SerializeField] private TMP_Text _headerKillsText;
        [SerializeField] private TMP_Text _headerPlayerText;
        [SerializeField] private TMP_Text _headerRankText;
        [SerializeField] private TMP_Text _killCountText;
        [SerializeField] private TMP_Text _myRankText;
        [SerializeField] private TMP_Text _rankEmptyText;
        [SerializeField] private TMP_Text _resultTitleText;
        [SerializeField] private SimpleListView _rankboardList;

        public event Action BackLobbyClicked;

        public override void ValidateBindings(Action<string> reportMissing)
        {
            Required(_backLobbyButton, nameof(_backLobbyButton), reportMissing);
            Required(_scoreboardContainer, nameof(_scoreboardContainer), reportMissing);
            Required(_backLobbyText, nameof(_backLobbyText), reportMissing);
            Required(_deathCountText, nameof(_deathCountText), reportMissing);
            Required(_headerDeathsText, nameof(_headerDeathsText), reportMissing);
            Required(_headerKillsText, nameof(_headerKillsText), reportMissing);
            Required(_headerPlayerText, nameof(_headerPlayerText), reportMissing);
            Required(_headerRankText, nameof(_headerRankText), reportMissing);
            Required(_killCountText, nameof(_killCountText), reportMissing);
            Required(_myRankText, nameof(_myRankText), reportMissing);
            Required(_rankEmptyText, nameof(_rankEmptyText), reportMissing);
            Required(_resultTitleText, nameof(_resultTitleText), reportMissing);
            RequiredList<ResultRankRow>(_rankboardList, nameof(_rankboardList), reportMissing);
        }

        protected override void OnBindView()
        {
            Listen(_backLobbyButton.onClick, () => BackLobbyClicked?.Invoke());
            BindListView(_rankboardList);
        }

        protected override void OnLanguageRefreshed() => _rankboardList.Refresh();

        public void ShowStaticHeaders()
        {
            SetTextKey(_backLobbyText, "Common.BackLobby");
            SetText(_headerRankText, "名次");
            SetText(_headerPlayerText, "玩家");
            SetText(_headerKillsText, "击杀");
            SetText(_headerDeathsText, "死亡");
            SetText(_rankEmptyText, "暂无排行");
        }

        public void ShowScoreboard(string reasonKey, int kills, int deaths, int rank)
        {
            _scoreboardContainer.gameObject.SetActive(true);
            _killCountText.gameObject.SetActive(true);
            _deathCountText.gameObject.SetActive(true);
            SetTextKey(_resultTitleText, reasonKey);
            SetTextKey(_killCountText, "UI.Result.Kills", kills);
            SetTextKey(_deathCountText, "UI.Result.Deaths", deaths);
            _myRankText.gameObject.SetActive(rank > 0);
            if (rank > 0) SetTextKey(_myRankText, "UI.Result.Rank", rank);
        }

        public void ShowEmptyScoreboard()
        {
            SetTextKey(_resultTitleText, "UI.Result.NoMatchData");
            _scoreboardContainer.gameObject.SetActive(false);
            _killCountText.gameObject.SetActive(false);
            _deathCountText.gameObject.SetActive(false);
            _myRankText.gameObject.SetActive(false);
        }

        public void RenderRankboard(IReadOnlyList<ResultPageData.Row> rows)
        {
            _rankboardList.Show<ResultPageData.Row, ResultRankRow>(rows, (view, row) =>
                view.Render(row.Rank.ToString(CultureInfo.InvariantCulture), row.Name,
                    Translate("UI.Result.Kills", row.Kills), Translate("UI.Result.Deaths", row.Deaths)));
            _rankEmptyText.gameObject.SetActive(rows == null || rows.Count == 0);
        }

        public void ClearRankboard() => _rankboardList.Clear();
    }
}
