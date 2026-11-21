using System.Threading;
using LiteFramework.Core.Fsm;
using LiteFramework.Core.Logging;
using LiteGame.App.Development;
using LiteGame.App.Pages;

namespace LiteGame.App.Lifecycle
{
    /// <summary>主菜单运行期。开发进房请求在此交给 Match。</summary>
    public sealed class ProcedureMain : ProcedureStageBase<ProcedureId, ProcedureArgs>
    {
        private readonly PageFlow _pages;
        private readonly IDevSession _dev;
        private bool _directEntryRequested;

        public ProcedureMain(CancellationToken rootToken = default, PageFlow pages = null, IDevSession dev = null)
            : base(rootToken)
        {
            _pages = pages;
            _dev = dev ?? NullDevSession.Instance;
        }

        protected override void RunAsync(IStageHost<ProcedureId, ProcedureArgs> m, in ProcedureArgs req, CancellationToken ct) { }

        public override void OnUpdate(IStageHost<ProcedureId, ProcedureArgs> m, float elapseSeconds)
        {
            // 开发直入跳过首屏，首次进入 Main 时发出训练场请求。
            if (_dev.DirectToTrainingEnabled && !_directEntryRequested)
            {
                _directEntryRequested = true;
                _dev.RequestEnter();
                Log.Info("[Main] 直入训练场：请求本地测试模式对局（DevStartupConfig.DirectToTraining）", LogTag.Procedure);
            }
            if (_dev.TakeEnterRequest())                        // 开发控制台/GM 面板/直入 同一消费点（读即清）
            {
                _dev.ApplyEnterDefaults();                      // 进房初值在此单点落值，任何入口语义一致
                _dev.SetActive(true);
                _pages?.CloseOpenPagesForBattle();               // dev 入口直入对局：在开页面会盖住 HUD，先收
                m.Request(ProcedureId.Match, new ProcedureArgs(testRoom: true));
            }
            if (_dev.TakeExitRequest())                         // 主菜单里点退出：只关模式（对局内由 Battle 消费=离场）
            {
                _dev.SetActive(false);
            }
        }
    }
}
