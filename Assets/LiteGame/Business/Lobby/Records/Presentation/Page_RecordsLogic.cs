using UnityEngine;
using UnityEngine.UI;
using LiteFramework.Services.UI.Widgets.List;
using LiteGame.App.Contracts.Diagnostics;
using LiteGame.Business.Lobby.Records.Logic.Contracts;
using LiteGame.HotFramework.UI.Pages;
using System;
using System.Collections.Generic;
using Cysharp.Threading.Tasks;
using LiteFramework.Services.UI.Form;
using LiteFramework.Core.Logging;
using LiteFramework.Adapters.Unity.Async;

namespace LiteGame.Business.Lobby.Records.Presentation
{
    /// <summary>最近战绩页：进入即查最近 N 局（空表/未配置 = 空态），行点击无动作，返回大厅。</summary>
    public sealed class Page_RecordsLogic : PageLogicBase
    {
        [SerializeField] private Button _backButton;
        [SerializeField] private Text _backText;
        [SerializeField] private Text _emptyText;
        [SerializeField] private Text _headerKillsText;
        [SerializeField] private Text _headerReasonText;
        [SerializeField] private Text _headerTimeText;
        [SerializeField] private Text _titleText;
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
            LoadAsync().ForgetLogged("Page_Records");
        }

        private async UniTask LoadAsync()
        {
            int generation = Form.DisplayGeneration;
            IReadOnlyList<MetaRecordRow> rows;
            try
            {
                var result = await Context.Records.ListRecordsAsync(Form.DisplayToken);
                rows = result.Ok ? result.Value : null;
            }
            catch (OperationCanceledException) { return; }
            catch (Exception ex)
            {
                Log.Error("战绩查询失败:" + ex.Message, GameLogTags.Meta);
                rows = null;
            }
            if (!Form.IsDisplayCurrent(generation)) return;

            if (rows == null || rows.Count == 0)
            {
                Empty();
                return;
            }
            _emptyText.gameObject.SetActive(false);
            Push(rows);
        }

        private void Push(IReadOnlyList<MetaRecordRow> rows)
        {
            PageListSource.Show<MetaRecordRow, MatchRecordRow>(_recordsList, rows, (view, row) =>
                view.Render(row.TimeText, Translate("UI.Result.Kills", row.Kills), Translate("UI.Result.Reason." + row.Reason)));
        }

        protected override void OnLanguageChanged() => _recordsList.Refresh();

        protected override void OnPageHide() => PageListSource.Clear(_recordsList);

        private void Empty()
        {
            _emptyText.gameObject.SetActive(true);
            SetTextKey(_emptyText, "UI.Records.Empty");
            PageListSource.Clear(_recordsList);
        }
    }
}
