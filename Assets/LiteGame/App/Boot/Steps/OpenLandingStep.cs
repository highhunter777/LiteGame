using System.Threading;
using Cysharp.Threading.Tasks;
using LiteFramework.Services.Boot;
using LiteGame.App.Flow.Stages;
using LiteGame.App.Boot;
using LiteGame.App.UI;

namespace LiteGame.App.Boot.Steps
{
    /// <summary>步骤 5：等待首帧驱动就绪、挂载开发工具、打开首屏并启动主流程状态机。</summary>
    internal sealed class OpenLandingStep : IBootStep
    {
        private readonly BootContext _ctx;

        public OpenLandingStep(BootContext ctx) => _ctx = ctx;

        public string Name => "Landing";
        public float Weight => 0.10f;

        public async UniTask ExecuteAsync(CancellationToken ct)
        {
            ct.ThrowIfCancellationRequested();
            await UniTask.NextFrame(PlayerLoopTiming.LastUpdate, ct);

            IDevAssembly dev = DevHooks.Current;
            dev?.InjectRuntimeTuners(_ctx.HostObject, _ctx.WorldClock, _ctx.UIClock, _ctx.Events, _ctx.Infrastructure.Commands);
            dev?.ArmProbes(_ctx.Battle.PrefabLeases, _ctx.Battle.Input, _ctx.Ui.UI);

            using var inputPause = _ctx.Ui.UI.PauseInput();
            PageFlow.Landing landing = (dev?.IsDirectLocalBattleEnabled ?? false)
                ? PageFlow.Landing.None
                : _ctx.Account.MetaLogin.IsConfigured ? PageFlow.Landing.Login : PageFlow.Landing.Offline;
            await _ctx.PageFlow.OpenLandingAsync(landing, ct);
            ct.ThrowIfCancellationRequested();
            _ctx.Procedures.Start(ProcedureId.Main);
        }
    }
}
