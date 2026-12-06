#if UNITY_EDITOR || DEVELOPMENT_BUILD || LITEFRAMEWORK_DEBUG
using System;
using LiteFramework.Core.Event;
using LiteFramework.Core.Scope;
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
    /// 直接订阅 Match <see cref="IEventBus"/> 的 <see cref="HitFeedbackContext"/> 信号，发布形态无实现 = 零开销。
    /// </summary>
    public sealed class DevBattleOverlay : IBattleDevOverlay
    {
        private BattleHeadshotDebugDrawer _headshotDebug;
        private AutoHeadshotRig _autoHeadshot;
        private SubscriptionBag _eventSubs;
        private InputService _input;
        private Func<UnityEngine.Vector3?> _aimPointOf;

        public void SetAimPointSource(Func<UnityEngine.Vector3?> aimPointOf) => _aimPointOf = aimPointOf;

        public void Attach(RollbackSim sim, long localEntityId, InputService input, IEventBus events)
        {
            if (sim == null) throw new ArgumentNullException(nameof(sim));
            AttachState(sim.State, localEntityId, input, events);
        }

        public void AttachOffline(WorldState state, long localEntityId, InputService input, IEventBus events)
        {
            if (state == null) throw new ArgumentNullException(nameof(state));
            AttachState(state, localEntityId, input, events);
        }

        private void AttachState(WorldState state, long localEntityId, InputService input, IEventBus events)
        {
            _eventSubs?.Dispose();
            _eventSubs = new SubscriptionBag();
            _input = input;
            _headshotDebug = new BattleHeadshotDebugDrawer(state, TestModeRuntime.Current.VisualDebug, localEntityId, _aimPointOf);
            _autoHeadshot = new AutoHeadshotRig(state, localEntityId);
            if (events != null && !events.IsDisposed)
            {
                events.SubscribeSignal<HitFeedbackContext>(_eventSubs, _headshotDebug.OnHitFeedback);
                events.SubscribeSignal<HitFeedbackContext>(_eventSubs, _autoHeadshot.OnHitFeedback);
            }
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
                _autoHeadshot.Disable();
            }
            _autoHeadshot?.Tick();
        }

        public void Detach()
        {
            _eventSubs?.Dispose();
            _eventSubs = null;
            _headshotDebug?.Dispose();
            _headshotDebug = null;
            _autoHeadshot?.Disable();
            _autoHeadshot = null;
            _input = null;
        }
    }
}
#endif
