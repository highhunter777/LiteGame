using LiteGame.Battle.Session.Local.Logic;
using LiteGame.Battle.Session.Local.Logic.Contracts;
using System;
using System.Threading;
using LiteFramework.Core.Fsm;
using LiteFramework.Core.Logging;
using LiteGame.App.Composition.Development;
using LiteGame.App.Contracts.BattleLifecycle;

namespace LiteGame.App.Flow.Stages
{
    /// <summary>主菜单运行期。开发进房请求在此交给 Match。</summary>
    public sealed class ProcedureMain : ProcedureStageBase<ProcedureId, ProcedureArgs>
    {
        private readonly Func<LocalBattleRequest, BattleLaunchResult> _launchLocalBattle;
        private readonly IDevSession _dev;
        private bool _directEntryRequested;

        public ProcedureMain(CancellationToken rootToken = default, IDevSession dev = null,
            Func<LocalBattleRequest, BattleLaunchResult> launchLocalBattle = null)
            : base(rootToken)
        {
            _launchLocalBattle = launchLocalBattle;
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
                Log.Info("[Main] 请求启动本地测试会话", LogTag.Procedure);
            }
            if (_dev.TakeEnterRequest(out LocalBattleRequest request))
            {
                if (_launchLocalBattle == null) throw new InvalidOperationException("本地测试入口未装配");
                BattleLaunchResult result = _launchLocalBattle(request);
                if (result.Ok)
                {
                    _dev.ApplyEnterDefaults();
                    _dev.SetActive(true);
                }
                else Log.Warning($"无法启动本地测试会话：{result.Reason}", LogTag.Procedure);
            }
            if (_dev.TakeExitRequest())                         // 主菜单里点退出：只关模式（对局内由 Battle 消费=离场）
            {
                _dev.SetActive(false);
            }
        }
    }
}
