#if UNITY_EDITOR || DEVELOPMENT_BUILD || LITEFRAMEWORK_DEBUG
using System;
using LiteGame.Battle.Combat.Feedback.Presentation;
using LiteGame.Battle.Combat.Input.Logic;
using LiteGame.Battle.Simulation.Prediction.Logic;
using LiteGame.Battle.World.View.Presentation.Assembly;
using LiteGame.Dev.Cheats;
using LiteSim.World;

namespace LiteGame.Dev.Diagnostics
{
    /// <summary>
    /// 对局开发叠加层实现：人形多胶囊受击盒与测试弹道射线绘制 + 爆头自动验证件（替换输入源）。
    /// 支持联机（RollbackSim）与单人靶场（离线 WorldState），发布形态无实现 = 零开销。
    /// </summary>
    public sealed class DevBattleOverlay : IBattleDevOverlay
    {
        private BattleHeadshotDebugDrawer _headshotDebug;
        private AutoHeadshotRig _autoHeadshot;
        private InputService _input;
        private Func<UnityEngine.Vector3?> _aimPointOf;

        public void SetAimPointSource(Func<UnityEngine.Vector3?> aimPointOf) => _aimPointOf = aimPointOf;

        public void Attach(RollbackSim sim, long localEntityId, InputService input,
            Action<IHitFeedbackConsumer> register)
        {
            if (sim == null) throw new ArgumentNullException(nameof(sim));
            AttachState(sim.State, localEntityId, input, register);
        }

        public void AttachOffline(WorldState state, long localEntityId, InputService input,
            Action<IHitFeedbackConsumer> register)
        {
            if (state == null) throw new ArgumentNullException(nameof(state));
            AttachState(state, localEntityId, input, register);
        }

        private void AttachState(WorldState state, long localEntityId, InputService input,
            Action<IHitFeedbackConsumer> register)
        {
            _input = input;
            _headshotDebug = new BattleHeadshotDebugDrawer(state, TestModeRuntime.Current.VisualDebug, localEntityId, _aimPointOf);
            _autoHeadshot = new AutoHeadshotRig(state, localEntityId);
            register?.Invoke(_headshotDebug);
            register?.Invoke(_autoHeadshot);
        }

        public void TickPreSample()
        {
            _headshotDebug?.Tick();
            if (TestModeRuntime.Current.AutoHeadshot)
            {
                if (_autoHeadshot != null && !_autoHeadshot.Active) _autoHeadshot.Enable(_input);
            }
            else if (_autoHeadshot != null && _autoHeadshot.Active)
            {
                _autoHeadshot.Disable();            // 还原设备源（与离场清理同一路径）
            }
            _autoHeadshot?.Tick();
        }

        public void Detach()
        {
            _headshotDebug?.Dispose();
            _headshotDebug = null;
            _autoHeadshot?.Disable();               // 先关闭（还原设备源），再弃引用
            _autoHeadshot = null;
            _input = null;
        }
    }
}
#endif
