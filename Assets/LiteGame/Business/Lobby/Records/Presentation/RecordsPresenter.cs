using System;
using System.Collections.Generic;
using System.Threading;
using Cysharp.Threading.Tasks;
using LiteFramework.Adapters.Unity;
using LiteFramework.Core.Logging;
using LiteGame.App.Contracts;
using LiteGame.Business.Lobby.Loadout.Presentation;
using LiteGame.Business.Lobby.Records.Logic.Contracts;
using LiteGame.HotFramework.UI.Mvp;
using LiteGame.HotFramework.UI.Runtime;

namespace LiteGame.Business.Lobby.Records.Presentation
{
    public interface IRecordsPageView : IUIPageView, ILobbyTopBarView
    {
        void ShowStaticHeaders();
        void ClearList();
        void ShowEmpty();
        void ShowRecords(IReadOnlyList<MetaRecordRow> rows);
    }

    /// <summary>最近战绩页纯 C# Presenter：挂载公共顶栏子 Presenter，拉取战绩并驱动纯 View 渲染。</summary>
    public sealed class RecordsPresenter : PagePresenterBase<IRecordsPageView>
    {
        private readonly IRecordsQuery _records;

        public RecordsPresenter(IRecordsQuery records)
        {
            _records = records ?? throw new ArgumentNullException(nameof(records));
        }

        protected override void OnInit(IUIData data)
        {
            AddSubPresenter(new LobbyTopBarSubPresenter(PageIds.Page_Records, View));
        }

        protected override void OnShow(IUIData data)
        {
            View.ShowStaticHeaders();
            View.ClearList();
            LoadAsync(DisplayGeneration, DisplayToken).ForgetLogged("RecordsPresenter");
        }

        protected override void OnHide()
        {
            View.ClearList();
        }

        private async UniTask LoadAsync(int generation, CancellationToken ct)
        {
            IReadOnlyList<MetaRecordRow> rows;
            try
            {
                var result = await _records.ListRecordsAsync(ct);
                rows = result.Ok ? result.Value : null;
            }
            catch (OperationCanceledException) { return; }
            catch (Exception ex)
            {
                Log.Error("战绩查询失败:" + ex.Message, GameLogTags.Meta);
                rows = null;
            }
            if (!IsDisplayCurrent(generation)) return;

            if (rows == null || rows.Count == 0)
            {
                View.ShowEmpty();
                return;
            }
            View.ShowRecords(rows);
        }
    }
}
