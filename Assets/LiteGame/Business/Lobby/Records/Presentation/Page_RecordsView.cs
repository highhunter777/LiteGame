using System;
using System.Collections.Generic;
using LiteGame.Business.Lobby.Loadout.Presentation;
using LiteGame.Business.Lobby.Records.Logic.Contracts;
using LiteGame.HotFramework.UI.Mvp;
using LiteGame.HotFramework.UI.Widgets;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace LiteGame.Business.Lobby.Records.Presentation
{
    /// <summary>最近战绩页纯 View：控件绑定、返回信号转发与列表渲染。</summary>
    public sealed class Page_RecordsView : PageViewBase, IRecordsPageView
    {
        [SerializeField] private Button _backButton;
        [SerializeField] private TMP_Text _backText;
        [SerializeField] private TMP_Text _emptyText;
        [SerializeField] private TMP_Text _headerKillsText;
        [SerializeField] private TMP_Text _headerReasonText;
        [SerializeField] private TMP_Text _headerTimeText;
        [SerializeField] private TMP_Text _titleText;
        [SerializeField] private SimpleListView _recordsList;

        public event Action<int> TopNavRequested { add { } remove { } }
        public event Action BackRequested;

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

        protected override void OnBindView()
        {
            Listen(_backButton.onClick, () => BackRequested?.Invoke());
            BindListView(_recordsList);
        }

        protected override void OnLanguageRefreshed() => _recordsList.Refresh();

        public void ShowStaticHeaders()
        {
            SetTextKey(_titleText, "UI.Lobby.Records");
            SetTextKey(_backText, "Common.BackLobby");
            SetText(_headerTimeText, "时间");
            SetText(_headerKillsText, "击杀");
            SetText(_headerReasonText, "结束原因");
            _emptyText.gameObject.SetActive(false);
        }

        public void ClearList() => _recordsList.Clear();

        public void ShowRecords(IReadOnlyList<MetaRecordRow> rows)
        {
            _emptyText.gameObject.SetActive(false);
            _recordsList.Show<MetaRecordRow, MatchRecordRow>(rows, (view, row) =>
                view.Render(row.TimeText, Translate("UI.Result.Kills", row.Kills), Translate("UI.Result.Reason." + row.Reason)));
        }

        public void ShowEmpty()
        {
            _emptyText.gameObject.SetActive(true);
            SetTextKey(_emptyText, "UI.Records.Empty");
            _recordsList.Clear();
        }
    }
}
