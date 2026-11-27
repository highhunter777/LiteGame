using TMPro;
using UnityEngine;
using UnityEngine.UI;
using LiteGame.HotFramework.UI.Widgets;
using LiteGame.App.Contracts;
using LiteGame.Business.Lobby.Records.Logic.Contracts;
using LiteGame.HotFramework.UI.Pages;
using System;
using System.Collections.Generic;
using Cysharp.Threading.Tasks;
using LiteGame.HotFramework.UI.Runtime;
using LiteFramework.Core.Logging;
using LiteFramework.Adapters.Unity;

namespace LiteGame.Business.Lobby.Records.Presentation
{
    /// <summary>最近战绩页 View：绑定控件与渲染，查询与空态决策委托给 <see cref="RecordsPresenter"/>。</summary>
    public sealed class Page_RecordsLogic : PageLogicBase, IRecordsPageView
    {
        [SerializeField] private Button _backButton;
        [SerializeField] private TMP_Text _backText;
        [SerializeField] private TMP_Text _emptyText;
        [SerializeField] private TMP_Text _headerKillsText;
        [SerializeField] private TMP_Text _headerReasonText;
        [SerializeField] private TMP_Text _headerTimeText;
        [SerializeField] private TMP_Text _titleText;
        [SerializeField] private SimpleListView _recordsList;

        public override void ValidateBindings(Action<string> reportMissing)
        {
            Required(_backButton, nameof(_backButton), reportMissing);
            Required(_backText, nameof(_backText), reportMissing);
            Required(_emptyText, nameof(_emptyText), reportMissing);
            Required(_headerKillsText, nameof(_headerKillsText), reportMissing);
            Required(_headerReasonText, nameof(_headerReasonText), reportMissing);
            Required(_headerTimeText, nameof(_headerTimeText), reportMissing);
            Required(_titleText, nameof(_titleText), reportMissing);
            RequiredList<MatchRecordRow>(_recordsList, nameof(_recordsList), reportMissing);
        }

        private RecordsPageServices Context => RequireContext<RecordsPageServices>();

        protected override void OnShow(IUIData data)
        {
            if (Services == null) return;
            SetTextKey(_titleText, "UI.Lobby.Records");
            SetTextKey(_backText, "Common.BackLobby");
            SetText(_headerTimeText, "时间");
            SetText(_headerKillsText, "击杀");
            SetText(_headerReasonText, "结束原因");
            OnButtonClick(_backButton, CloseSelf);
            _emptyText.gameObject.SetActive(false);
            PageListSource.Clear(_recordsList);
            var presenter = new RecordsPresenter(this, Context.Records, Form.IsDisplayCurrent);
            presenter.LoadAsync(Form.DisplayGeneration, Form.DisplayToken).ForgetLogged("Page_Records");
        }

        void IRecordsPageView.ShowRecords(IReadOnlyList<MetaRecordRow> rows)
        {
            _emptyText.gameObject.SetActive(false);
            PageListSource.Show<MetaRecordRow, MatchRecordRow>(_recordsList, rows, (view, row) =>
                view.Render(row.TimeText, Translate("UI.Result.Kills", row.Kills), Translate("UI.Result.Reason." + row.Reason)));
        }

        protected override void OnLanguageChanged() => _recordsList.Refresh();

        protected override void OnPageHide() => PageListSource.Clear(_recordsList);

        void IRecordsPageView.ShowEmpty()
        {
            _emptyText.gameObject.SetActive(true);
            SetTextKey(_emptyText, "UI.Records.Empty");
            PageListSource.Clear(_recordsList);
        }
    }
}
