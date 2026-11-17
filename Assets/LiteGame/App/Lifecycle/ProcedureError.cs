using LiteFramework.Core.Logging;
using LiteFramework.Core.Errors;
using LiteFramework.Core.Fsm;
using LiteFramework.Hosting.Recovery;
using System;
using System.Threading;
using Cysharp.Threading.Tasks;
using LiteFramework;
using LiteGame.Bootstrap;
using LiteFramework.Adapters.Unity.Async;



namespace LiteGame.App.Lifecycle
{
    /// <summary>
    /// 错误流程：任何流程 Fail 后的落点。
    /// </summary>
    public sealed class ProcedureError : ProcedureStageBase<ProcedureId, ProcedureArgs>
    {
        private readonly ErrorRecoveryService _recovery;

        public ProcedureError(CancellationToken rootToken = default, ErrorRecoveryService recovery = null)
            : base(rootToken)
        {
            _recovery = recovery;
        }

        protected override void RunAsync(IStageHost<ProcedureId, ProcedureArgs> m, in ProcedureArgs req, CancellationToken ct)
            => RunAsyncCore(m, req.Error, ct).ForgetLogged("ProcedureError");

        private async UniTask RunAsyncCore(IStageHost<ProcedureId, ProcedureArgs> m, Exception error, CancellationToken ct)
        {
            LaunchLoading.End();                     // 兜底：任何流程泄漏的启动走廊在此收口（错误 UI 不能被遮罩挡住）
            ErrorKind kind = ErrorRecoveryService.Classify(error);
            string message = error?.Message ?? "(payload 无 Error)";
            try
            {
                Log.Error($"启动失败[{kind}]，停机待查:{message}", LogTag.Procedure);
                BootstrapErrorPresenter.Show(message, kind);
                Log.Error($"{BootstrapErrorPresenter.SmokeMarker} minimal error UI shown - kind={kind} - see Player.log", LogTag.Procedure);

                if (_recovery == null) return;
                RecoveryOutcome outcome = await _recovery.HandleAsync(error, "bootstrap.error", null, ct);
                Log.Error($"{BootstrapErrorPresenter.SmokeMarker} recovery result={outcome.Result} action={outcome.Action}", LogTag.Procedure);
            }
            catch (OperationCanceledException) { /* 正常取消，静默 */ }
            catch (Exception recoveryEx)
            {
                Log.Error($"{BootstrapErrorPresenter.SmokeMarker} 恢复动作失败:{recoveryEx.Message}", LogTag.Procedure);
            }
        }
    }
}
