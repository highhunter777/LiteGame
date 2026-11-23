using System;
using System.Collections.Generic;
using System.Threading;
using Cysharp.Threading.Tasks;
using LiteFramework.Core.Logging;
using LiteGame.App.Contracts;
using LiteGame.Business.Lobby.Records.Logic.Contracts;
using LiteGame.HotFramework.UI.Runtime;
using LiteGame.HotFramework.UI.Navigation;
using LiteGame.HotFramework.UI.Pages;

namespace LiteGame.Business.Lobby.Records.Presentation
{
    internal interface IRecordsPageView
    {
        void ShowEmpty();
        void ShowRecords(IReadOnlyList<MetaRecordRow> rows);
    }

    /// <summary>最近战绩页 Presenter：负责拉取战绩、异常降级与代次校验，驱动纯 View 渲染。</summary>
    internal sealed class RecordsPresenter
    {
        private readonly IRecordsPageView _view;
        private readonly IRecordsQuery _records;
        private readonly Func<int, bool> _isDisplayCurrent;

        public RecordsPresenter(IRecordsPageView view, IRecordsQuery records, Func<int, bool> isDisplayCurrent)
        {
            _view = view ?? throw new ArgumentNullException(nameof(view));
            _records = records ?? throw new ArgumentNullException(nameof(records));
            _isDisplayCurrent = isDisplayCurrent ?? throw new ArgumentNullException(nameof(isDisplayCurrent));
        }

        public async UniTask LoadAsync(int generation, CancellationToken ct)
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
            if (!_isDisplayCurrent(generation)) return;

            if (rows == null || rows.Count == 0)
            {
                _view.ShowEmpty();
                return;
            }
            _view.ShowRecords(rows);
        }
    }

    public sealed class RecordsPageServices : PageServices
    {
        public RecordsPageServices(UINavigationController nav, UIService ui, IRecordsQuery records) : base(nav, ui)
        {
            Records = records ?? throw new ArgumentNullException(nameof(records));
        }

        public IRecordsQuery Records { get; }
    }
}
