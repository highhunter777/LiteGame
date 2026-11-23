using UnityEngine;
using UnityEngine.UI;
using LiteFramework.Services.UI.Widgets.List;
using System;
using System.Collections.Generic;
using System.Globalization;
using LiteFramework.Services.UI.Form;
using LiteFramework.Services.UI.Navigation;
using LiteFramework.Services.UI.Service;
using LiteGame.App.Contracts.Navigation;
using LiteGame.HotFramework.UI.Pages;

namespace LiteGame.Battle.Settlement.Presentation
{
    /// <summary>结算页：本机摘要 ＋ 玩家排行列表（名次口径在 C#，本页只做行投影）。</summary>
    public sealed class Page_ResultLogic : PageLogicBase
    {
        [SerializeField] private Button _backLobbyButton;
        [SerializeField] private RectTransform _scoreboardContainer;
        [SerializeField] private Text _backLobbyText;
        [SerializeField] private Text _deathCountText;
        [SerializeField] private Text _headerDeathsText;
        [SerializeField] private Text _headerKillsText;
        [SerializeField] private Text _headerPlayerText;
        [SerializeField] private Text _headerRankText;
        [SerializeField] private Text _killCountText;
        [SerializeField] private Text _myRankText;
        [SerializeField] private Text _rankEmptyText;
        [SerializeField] private Text _resultTitleText;
        [SerializeField] private SimpleListView _rankboardList;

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

        protected override void OnShow(IUIData data)
        {
            SetTextKey(_backLobbyText, "Common.BackLobby");
            SetText(_headerRankText, "名次");
            SetText(_headerPlayerText, "玩家");
            SetText(_headerKillsText, "击杀");
            SetText(_headerDeathsText, "死亡");
            SetText(_rankEmptyText, "暂无排行");
            OnButtonClick(_backLobbyButton, () => RequireContext<ResultPageServices>().ReturnToLobby());

            if (data is ResultPageData result && result.HasResult)
            {
                Scoreboard(result);
                PushRankboard(result.Rows);
                return;
            }
            Empty();
            PushRankboard(null);
        }

        private void PushRankboard(IReadOnlyList<ResultPageData.Row> ranks)
        {
            PageListSource.Show<ResultPageData.Row, ResultRankRow>(_rankboardList, ranks, (view, row) =>
                view.Render(row.Rank.ToString(CultureInfo.InvariantCulture), row.Name,
                    Translate("UI.Result.Kills", row.Kills), Translate("UI.Result.Deaths", row.Deaths)));
            _rankEmptyText.gameObject.SetActive(ranks == null || ranks.Count == 0);
        }

        protected override void OnLanguageChanged() => _rankboardList.Refresh();

        protected override void OnPageHide() => PageListSource.Clear(_rankboardList);

        private void Scoreboard(ResultPageData data)
        {
            _scoreboardContainer.gameObject.SetActive(true);
            _killCountText.gameObject.SetActive(true);
            _deathCountText.gameObject.SetActive(true);
            string reasonKey = "UI.Result.Reason." + data.Reason;      // 值域随枚举（设计 §8）；键在运行期拼
            SetTextKey(_resultTitleText, reasonKey);
            SetTextKey(_killCountText, "UI.Result.Kills", data.Kills);
            SetTextKey(_deathCountText, "UI.Result.Deaths", data.Deaths);
            _myRankText.gameObject.SetActive(data.Rank > 0);
            if (data.Rank > 0) SetTextKey(_myRankText, "UI.Result.Rank", data.Rank);
        }

        private void Empty()
        {
            SetTextKey(_resultTitleText, "UI.Result.NoMatchData");
            _scoreboardContainer.gameObject.SetActive(false);
            _killCountText.gameObject.SetActive(false);
            _deathCountText.gameObject.SetActive(false);
            _myRankText.gameObject.SetActive(false);
        }
    }

    public sealed class ResultPageServices : PageServices
    {
        public ResultPageServices(UINavigationController nav, UIService ui, Action returnToLobby) : base(nav, ui)
        {
            ReturnToLobby = returnToLobby ?? throw new ArgumentNullException(nameof(returnToLobby));
        }

        public static void RegisterPage(Action<int, PageServices> bind, UINavigationController nav, UIService ui,
            Action returnToLobby)
        {
            if (bind == null) throw new ArgumentNullException(nameof(bind));
            bind(PageIds.Page_Result, new ResultPageServices(nav, ui, returnToLobby));
        }

        public Action ReturnToLobby { get; }
    }
}
