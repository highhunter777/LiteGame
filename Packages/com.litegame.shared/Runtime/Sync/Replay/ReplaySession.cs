using LiteSync.Pipeline;
using LiteSim.Combat.Config;
using LiteSim.Combat;
using LiteSim.Input;
using LiteSim.Map;
using LiteSim.Match;
using LiteSim.Pipeline;
using LiteSim.Weapon;
using LiteSim.World;
using System;
namespace LiteSync.Replay
{
    /// <summary>纯世界执行与恢复：持有步进配置、快照环及实时帧驱动，不作输入预测或权威判定。</summary>
    public sealed class ReplaySession
    {
        private readonly MapData _map;
        private readonly CombatConfig _values;
        private readonly WeaponCatalog _weapons;
        private readonly MatchTestRules _rules;
        private readonly bool _resolveCombat;
        private readonly FrameDriver _driver = new FrameDriver();
        private readonly Action<WorldState> _onLogicalFrame;
        private Action<WorldState> _onFrame;
        public WorldState State { get; }
        public SnapshotRing Ring { get; }
        public ReplaySession(WorldState state, MapData map, in CombatConfig values, WeaponCatalog weapons,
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
        public void Tick(float realDelta, SimInputFrame[] inputs, Action<WorldState> onFrame)
        {
            _onFrame = onFrame;
            try
            {
                _driver.Tick(realDelta, State, _map, inputs, _values, _weapons, _onLogicalFrame, _rules, _resolveCombat);
            }
            finally { _onFrame = null; }
        }
        private void OnLogicalFrame(WorldState state)
        {
            Ring.Capture(state.Frame, state);
            _onFrame?.Invoke(state);
        }
        public bool TryRestore(int frame) => Ring.TryRestore(frame, State);
        public void Restore(WorldState source) => source.CopyTo(State);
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
