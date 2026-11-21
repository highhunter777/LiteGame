using System.Threading;
using Cysharp.Threading.Tasks;

namespace LiteGame.App.Contracts.BattleLifecycle
{
    /// <summary>Requests online battle exit, including cancellation of pending entry.</summary>
    public interface IBattleTerminator
    {
        /// <summary>Returns whether there was an entry or battle to leave.</summary>
        bool LeaveMatch();

        /// <summary>
        /// Waits for cleanup. Returns false on cleanup failure or timeout.
        /// Cancellation ends the wait without changing the underlying cleanup.
        /// </summary>
        UniTask<bool> LeaveMatchAsync(CancellationToken ct = default);
    }
}
