using System.Threading;
using LiteFramework.Core.Fsm;

namespace LiteGame.App.GameFlow.Stages
{
    /// <summary>主菜单运行期阶段。</summary>
    public sealed class ProcedureMain : ProcedureStageBase<ProcedureId, ProcedureArgs>
    {
        public ProcedureMain(CancellationToken rootToken = default)
            : base(rootToken)
        {
        }

        protected override void RunAsync(IStageHost<ProcedureId, ProcedureArgs> m, in ProcedureArgs req, CancellationToken ct) { }
    }
}
