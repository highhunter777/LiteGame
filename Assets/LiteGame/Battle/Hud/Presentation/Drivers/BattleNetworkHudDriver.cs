using LiteFramework.Core.Event;
using LiteFramework.Services.Presentation;
using LiteFramework.Core.Scope;
using System;
using System.Globalization;
using LiteNet.Quality;
using TMPro;
using UnityEngine;

namespace LiteGame.Battle.Hud.Presentation.Drivers
{
    /// <summary>
    /// 网络质量 HUD 表现组件：显示 RTT / 丢包千分比。
    /// </summary>
    public sealed class BattleNetworkHudDriver : IPresentationComponent
    {
        public PresentationPhase Phase => PresentationPhase.Hud;
        public int Order => 40;

        public void Attach(IEventBus events, SubscriptionBag subscriptions) { }
        void IPresentationComponent.Tick(float deltaSeconds) => Tick();
        private readonly Func<NetworkQuality> _quality;
        private readonly GameObject _root;
        private readonly TextMeshProUGUI _text;

        private bool _lastShow;
        private int _lastRtt = int.MinValue;
        private int _lastLoss = int.MinValue;
        private bool _disposed;

        public BattleNetworkHudDriver(Func<NetworkQuality> quality, GameObject root, TextMeshProUGUI text)
        {
            _quality = quality;                             // null = 无源（恒显离线口径）
            _root = root ?? throw new ArgumentNullException(nameof(root));
            _text = text ?? throw new ArgumentNullException(nameof(text));
            _root.SetActive(false);                         // 缺省隐藏（首帧按事实开关——避免加载闪一下）
        }

        /// <summary>每渲染帧（视图状态的消费者——同面板/排行榜/击杀提示同拍）。</summary>
        public void Tick()
        {
            if (_disposed) return;

            NetworkQuality q = _quality != null ? _quality() : NetworkQuality.None;
            bool show = q.Connected && q.HasSample;
            if (show != _lastShow)
            {
                _lastShow = show;
                _root.SetActive(show);
            }
            if (!show) return;

            if (q.RttMs == _lastRtt && q.LossPermille == _lastLoss) return;
            _lastRtt = q.RttMs;
            _lastLoss = q.LossPermille;
            // 千分比 → 百分比一位小数（Invariant：不受本机区域设置影响）。
            _text.text = string.Format(CultureInfo.InvariantCulture, "{0} ms · {1:0.0}%", q.RttMs, q.LossPermille / 10f);
        }

        /// <summary>离场收尾（HUD 实例随视图域销毁——本件只把件归位，幂等）。</summary>
        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true;
            if (_root != null) _root.SetActive(false);
        }
    }
}
