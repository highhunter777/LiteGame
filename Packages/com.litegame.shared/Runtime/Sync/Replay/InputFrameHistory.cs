using LiteSim.Input;
using System;
namespace LiteSync.Replay
{
    /// <summary>按帧保存确定性输入；返回的内部数组只在该环槽被覆写前有效。</summary>
    public sealed class InputFrameHistory
    {
        private readonly SimInputFrame[][] _inputs;
        private readonly int[] _frameIds;
        private readonly int _playerCount;
        public int Capacity { get; }
        public InputFrameHistory(int capacity, int playerCount)
        {
            Capacity = capacity;
            _playerCount = playerCount;
            _inputs = new SimInputFrame[capacity][];
            _frameIds = new int[capacity];
            for (int i = 0; i < capacity; i++)
            {
                _inputs[i] = new SimInputFrame[playerCount];
                _frameIds[i] = -1;
            }
        }
        public void Record(int frame, SimInputFrame[] inputs)
        {
            int slot = frame % Capacity;
            Array.Copy(inputs, _inputs[slot], _playerCount);
            _frameIds[slot] = frame;
        }
        public bool TryGet(int frame, out SimInputFrame[] inputs)
        {
            inputs = null;
            if (frame < 0) return false;
            int slot = frame % Capacity;
            if (_frameIds[slot] != frame) return false;
            inputs = _inputs[slot];
            return true;
        }
    }
}
