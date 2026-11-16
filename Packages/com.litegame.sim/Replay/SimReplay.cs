using LiteSim.Combat.Config;
using LiteSim.Combat;
using LiteSim.Input;
using LiteSim.Map;
using LiteSim.Match;
using LiteSim.Simulation;
using LiteSim.Weapons;
using LiteSim.World;
using System;
namespace LiteSim.Replay
{
    /// <summary>纯世界执行与恢复：持有步进配置、快照环及实时帧驱动，不作输入预测或权威判定。</summary>
    public sealed class SimReplay
    {
        private readonly SimMapData _map;
        private readonly CombatValues _values;
        private readonly WeaponTable _weapons;
        private readonly MatchTestRules _rules;
        private readonly bool _resolveCombat;
        private readonly FrameDriver _driver = new FrameDriver();
        private readonly Action<SimWorldState> _onLogicalFrame;
        private Action<SimWorldState> _onFrame;
        public SimWorldState State { get; }
        public SnapshotRing Ring { get; }
        public SimReplay(SimWorldState state, SimMapData map, in CombatValues values, WeaponTable weapons,
            int snapshotCapacity, MatchTestRules rules = null, bool resolveCombat = true)
        {
            State = state;
            _map = map;
            _values = values;
            _weapons = weapons;
            _rules = rules;
            _resolveCombat = resolveCombat;
            _onLogicalFrame = OnLogicalFrame;
            Ring = new SnapshotRing(snapshotCapacity);
            Ring.Capture(0, State);
        }
        public int PeekSteps(float realDelta) => _driver.PeekSteps(realDelta);
        public void Tick(float realDelta, SimInputFrame[] inputs, Action<SimWorldState> onFrame)
        {
            _onFrame = onFrame;
            try
            {
                _driver.Tick(realDelta, State, _map, inputs, _values, _weapons, _onLogicalFrame, _rules, _resolveCombat);
            }
            finally { _onFrame = null; }
        }
        private void OnLogicalFrame(SimWorldState state)
        {
            Ring.Capture(state.Frame, state);
            _onFrame?.Invoke(state);
        }
        public bool TryRestore(int frame) => Ring.TryRestore(frame, State);
        public void Restore(SimWorldState source) => source.CopyTo(State);
        /// <summary>重演闭区间；缺失输入时停止并返回 false，已执行帧不回退。重演事件不交付。</summary>
        public bool ReplayFrames(int firstFrame, int lastFrame, InputFrameHistory history, bool captureSnapshots)
        {
            for (int frame = firstFrame; frame <= lastFrame; frame++)
            {
                if (!history.TryGet(frame, out var inputs)) return false;
                SimStep.Step(State, _map, inputs, _values, _weapons, rules: _rules, resolveCombat: _resolveCombat);
                if (captureSnapshots) Ring.Capture(State.Frame, State);
                State.Events.Clear();
            }
            return true;
        }
    }
}
