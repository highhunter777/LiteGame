using LiteSim.Determinism;
using LiteSim.Input;
using LiteSim.Replay;
using System;

namespace LiteGame.Battle.Simulation.InputHistory.Logic
{
    /// <summary>
    /// 输入确认历史：纯输入帧由 InputFrameHistory 保存，本类持逐玩家预测标记与确认差异判定。
    /// </summary>
    public sealed class InputHistory
    {
        internal InputFrameHistory Frames { get; }
        private readonly bool[][] _predicted;
        private int Capacity => Frames.Capacity;
        private readonly int _playerCount;

        public InputHistory(int capacity, int playerCount)
        {
            _playerCount = playerCount;
            Frames = new InputFrameHistory(capacity, playerCount);
            _predicted = new bool[capacity][];
            for (int i = 0; i < capacity; i++)
            {
                _predicted[i] = new bool[playerCount];
            }
        }

        /// <summary>记录一帧输入（预测或真实；同帧重复 Record = 覆写）。<paramref name="predicted"/> 为 null = 全部输入均已确认。</summary>
        public void Record(int frame, SimInputFrame[] inputs, bool[] predicted)
        {
            int slot = frame % Capacity;
            Frames.Record(frame, inputs);
            if (predicted == null)
            {
                for (int i = 0; i < _playerCount; i++) _predicted[slot][i] = false;
            }
            else
            {
                Array.Copy(predicted, _predicted[slot], _playerCount);
            }
        }

        /// <summary>真实输入到达：就地覆盖该帧并清全部预测位；未记录的早到帧亦可直接入史（§5.5）。</summary>
        public void Overwrite(int frame, SimInputFrame[] realInputs)
        {
            int slot = frame % Capacity;
            Frames.Record(frame, realInputs);
            for (int i = 0; i < _playerCount; i++) _predicted[slot][i] = false;
        }

        /// <summary>取一帧输入与预测位（返回内部数组——零拷贝；环窗口外 false）。</summary>
        public bool TryGet(int frame, out SimInputFrame[] inputs, out bool[] predicted)
        {
            inputs = null;
            predicted = null;
            if (frame < 0) return false;

            int slot = frame % Capacity;
            if (!Frames.TryGet(frame, out inputs)) return false;

            predicted = _predicted[slot];
            return true;
        }

        /// <summary>该帧是否有任一玩家的输入仍为预测（回滚判定用；越界/未记录 false）。</summary>
        public bool IsAnyPredicted(int frame)
        {
            if (frame < 0) return false;

            int slot = frame % Capacity;
            if (!Frames.TryGet(frame, out _)) return false;

            for (int i = 0; i < _playerCount; i++)
                if (_predicted[slot][i]) return true;
            return false;
        }

        /// <summary>
        /// 该帧存储输入与给定真实输入是否**逐位不同**（回滚判定用）。
        /// </summary>
        public bool Differs(int frame, SimInputFrame[] real)
        {
            if (frame < 0) return true;

            if (!Frames.TryGet(frame, out var stored)) return true;

            for (int i = 0; i < _playerCount; i++)
            {
                ref SimInputFrame a = ref stored[i];
                if (a.EntityId != real[i].EntityId) return true; // lint-allow R3（64 位整型 Id 判等，非浮点精度比较）
                if (!BitMath.Equal(a.MoveX, real[i].MoveX)) return true;
                if (!BitMath.Equal(a.MoveZ, real[i].MoveZ)) return true;
                if (!BitMath.Equal(a.AimPointX, real[i].AimPointX)) return true;
                if (!BitMath.Equal(a.AimPointY, real[i].AimPointY)) return true;
                if (!BitMath.Equal(a.AimPointZ, real[i].AimPointZ)) return true;
                if (a.Buttons != real[i].Buttons) return true; // lint-allow R3（整型按键位判等，非浮点精度比较）
            }
            return false;
        }
    }
}
