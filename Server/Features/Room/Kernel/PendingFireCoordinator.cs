using System;
using LiteSim.Combat.Events;
using LiteSim.Input;
using LiteSim.Pipeline;
using LiteSim.World;

namespace Server.Features.Room.Kernel
{
    /// <summary>
    /// 房间开火延迟回溯协调器：持有每席位待判定开火槽位，负责入队、目标帧置 defer 位、武器门核验与回溯结算。
    /// </summary>
    internal sealed class PendingFireCoordinator
    {
        private readonly int _playerCount;
        private readonly int[] _viewFrames;
        private readonly int[] _ackSnapshots;
        private readonly int[] _targetFrames;
        private readonly bool[] _hasPending;

        public PendingFireCoordinator(int playerCount)
        {
            _playerCount = playerCount;
            _viewFrames = new int[playerCount];
            _ackSnapshots = new int[playerCount];
            _targetFrames = new int[playerCount];
            _hasPending = new bool[playerCount];
        }

        public void Queue(int playerId, int viewFrame, int ackSnapshot, int targetFrame)
        {
            _viewFrames[playerId] = viewFrame;
            _ackSnapshots[playerId] = ackSnapshot;
            _targetFrames[playerId] = targetFrame;
            _hasPending[playerId] = true;
        }

        public void ApplyDeferBit(int targetFrame, SimInputFrame[] frameInputs)
        {
            for (int i = 0; i < _playerCount; i++)
            {
                if (_hasPending[i] && _targetFrames[i] == targetFrame)
                    frameInputs[i].Buttons |= SimInputFrame.ButtonDeferHit;
            }
        }

        public void ConfirmFiredOrExpire(int frame, WorldState authSim, long[] entityIds, SimInputFrame[] frameInputs)
        {
            // 只有通过本帧武器门并产 Fire 的请求可回溯；空仓/冷却/死亡输入不能旁路资源门。
            for (int i = 0; i < _playerCount; i++)
            {
                bool fired = false;
                for (int j = 0; j < authSim.Events.Count; j++)
                {
                    if (authSim.Events.Items[j].Kind == FrameEventKind.Fire
                        && authSim.Events.Items[j].EntityId == entityIds[i])
                    {
                        fired = true;
                        break;
                    }
                }
                if (_hasPending[i] && _targetFrames[i] < frame) fired = false;
                _hasPending[i] &= fired;
                frameInputs[i].Buttons &= ~SimInputFrame.ButtonDeferHit;
            }
        }

        public void ConsumeAndCompensate(LagCompensator lagComp, WorldState authSim, long[] entityIds,
            Action captureFrameEvents, Action onFireProcessed)
        {
            for (int playerId = 0; playerId < _playerCount; playerId++)
            {
                if (!_hasPending[playerId]) continue;
                _hasPending[playerId] = false;

                lagComp.CompensateFire(playerId, entityIds[playerId], _viewFrames[playerId], _ackSnapshots[playerId]);
                SimStep.FlushCommands(authSim);
                captureFrameEvents();
                onFireProcessed();
            }
        }
    }
}
