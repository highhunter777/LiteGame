using System;
using LiteFramework.Core.Event;
using LiteFramework.Services.Presentation;
using LiteFramework.Core.Scope;
using TMPro;
using UnityEngine;

using LiteSim;
using LiteSim.Match;
using LiteSim.Pipeline;

namespace LiteGame.Battle.Hud.Presentation.Drivers
{
    /// <summary>
    /// 局时倒计时表现组件：读预测态 <c>Match.Phase/Timer</c>，整秒变化才写 <c>mm:ss</c>。
    /// </summary>
    public sealed class BattleMatchTimerDriver : IPresentationComponent
    {
        public PresentationPhase Phase => PresentationPhase.Hud;
        public int Order => 50;

        public void Attach(IEventBus events, SubscriptionBag subscriptions) { }
        void IPresentationComponent.Tick(float deltaSeconds) => Tick();
        /// <summary>不限时（<c>DurationFrames == 0</c>）与「已结束」在 <c>Timer==0</c> 上同值——靠 Phase 区分。</summary>
        private readonly IBattleReadModel _model;

        private readonly RectTransform _root;
        private readonly TextMeshProUGUI _text;

        private bool _lastVisible;
        private int _lastSeconds = int.MinValue;
        private int _lastPhase = -1;
        private bool _disposed;

        public BattleMatchTimerDriver(IBattleReadModel model, RectTransform root, TextMeshProUGUI text)
        {
            _model = model ?? throw new ArgumentNullException(nameof(model));
            _root = root ?? throw new ArgumentNullException(nameof(root));
            _text = text ?? throw new ArgumentNullException(nameof(text));
            _root.gameObject.SetActive(false);              // 缺省隐藏（首帧按事实开关——避免加载闪一下）
        }

        /// <summary>每渲染帧（视图状态的消费者——同面板/排行/击杀提示同拍）。</summary>
        public void Tick()
        {
            if (_disposed) return;

            if (!_model.TryGetMatchClock(out BattleMatchClockFacts clock) || !ShouldShow(in clock))
            {
                SetVisible(false);
                return;
            }

            SetVisible(true);
            SetClock(clock.Phase, SecondsOf(clock.RemainingFrames));
        }

        /// <summary>显示判据（设计 §对局倒计时）：未托管隐藏；Warmup/Running 且 Timer&gt;0 显示；
        /// Running 且 Timer==0 视为不限时隐藏；Finished 显示 00:00 直至拆除。</summary>
        private static bool ShouldShow(in BattleMatchClockFacts clock)
        {
            if (clock.Phase == MatchPhase.Finished) return true;      // 结束后冻结 00:00
            if (!MatchPhase.IsActive(clock.Phase)) return false;      // 未托管/未开赛：如实隐藏
            return clock.RemainingFrames > 0;                            // Timer==0 ⇒ 不限时
        }

        /// <summary>逻辑帧 → 整秒（上取整：剩 1 帧仍显示 00:01，归零才 00:00）。</summary>
        private static int SecondsOf(int remainingFrames)
            => remainingFrames <= 0 ? 0 : (remainingFrames + SimConstants.TickRate - 1) / SimConstants.TickRate;

        private void SetClock(int phase, int seconds)
        {
            if (phase == _lastPhase && seconds == _lastSeconds) return; // 阶段与整秒均未变不写
            _lastPhase = phase;
            _lastSeconds = seconds;
            string formatted = Format(seconds);
            _text.text = phase == MatchPhase.Warmup ? "热身 " + formatted : formatted;
        }

        /// <summary>整秒 → <c>mm:ss</c>（超 99 分钟不截断——分钟位按实际位数展开）。</summary>
        private static string Format(int totalSeconds)
        {
            int minutes = totalSeconds / 60;
            int seconds = totalSeconds % 60;
            return minutes < 100
                ? string.Format("{0:00}:{1:00}", minutes, seconds)
                : string.Format("{0}:{1:00}", minutes, seconds);
        }

        private void SetVisible(bool visible)
        {
            if (visible == _lastVisible) return;
            _lastVisible = visible;
            _root.gameObject.SetActive(visible);
            if (!visible)
            {
                _lastSeconds = int.MinValue;      // 再显时必写（隐藏期间秒值已过时）
                _lastPhase = -1;
            }
        }

        /// <summary>离场收尾（HUD 实例随视图域销毁——本件只把根归位，幂等）。</summary>
        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true;
            if (_root != null) _root.gameObject.SetActive(false);
            if (_text != null) _text.text = string.Empty;
        }
    }
}
