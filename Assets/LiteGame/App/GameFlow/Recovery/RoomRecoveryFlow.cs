using LiteGame.App.GameFlow.Battle;
using System;
using System.Threading;
using Cysharp.Threading.Tasks;
using LiteFramework.Core.Logging;
using LiteGame.HotFramework.UI.Feedback;
using LiteGame.App.UI;

namespace LiteGame.App.GameFlow.Recovery
{
    /// <summary>房间清理后的应用恢复流程：按操作代次反馈失败并恢复页面。</summary>
    internal sealed class RoomRecoveryFlow
    {
        private readonly PageFlow _pages;
        private readonly FeedbackService _feedback;
        private readonly CancellationToken _rootToken;

        public RoomRecoveryFlow(PageFlow pages, FeedbackService feedback, CancellationToken rootToken)
        {
            _pages = pages ?? throw new ArgumentNullException(nameof(pages));
            _feedback = feedback;
            _rootToken = rootToken;
        }

        public async UniTask RecoverAsync(RoomFlowOperation operation)
        {
            if (_rootToken.IsCancellationRequested || operation == null || operation.RecoverySuppressed) return;
            if (_pages.IsLoginOpen
                || !_pages.IsRecoveryGenerationCurrent(operation.RecoveryGeneration)) return;

            if (operation.RecoveryFailed)
            {
                if (_feedback != null)
                {
                    using CancellationTokenSource feedbackCts =
                        CancellationTokenSource.CreateLinkedTokenSource(_rootToken, operation.Token);
                    try
                    {
                        await _feedback.ShowErrorAsync(operation.RecoveryErrorTitle, operation.RecoveryErrorMessage,
                            retryable: false, mergeKey: "room.recovery", ct: feedbackCts.Token);
                    }
                    catch (OperationCanceledException) { }
                    catch (Exception ex)
                    {
                        Log.Error($"[Procedure] 房间失败反馈未完成（继续回大厅）:{ex.Message}", LogTag.Procedure);
                    }
                }
                else
                {
                    Log.Warning($"[Procedure] 房间失败反馈未接线（FeedbackService 缺失）："
                        + $"{operation.RecoveryErrorTitle}/{operation.RecoveryErrorMessage}", LogTag.Procedure);
                }
            }

            if (_rootToken.IsCancellationRequested || operation.RecoverySuppressed || _pages.IsLoginOpen) return;
            if (!_pages.IsRecoveryGenerationCurrent(operation.RecoveryGeneration)) return;
            if (operation.IsLocal)
            {
                await _pages.RestoreLocalBattlePagesAsync(_rootToken);
                return;
            }
            _pages.OnMatchEnded(operation.RecoveryCompleted, operation.RecoveryResult,
                operation.RecoveryPlayerId, operation.RecoveryGeneration);
        }

    }
}
