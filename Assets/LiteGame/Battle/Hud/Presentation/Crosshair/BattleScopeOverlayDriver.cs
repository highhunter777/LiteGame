using System;
using LiteFramework.Core.Event;
using LiteFramework.Services.Presentation;
using LiteFramework.Core.Scope;
using LiteGame.Battle.Combat.Feedback.Presentation;
using TMPro;
using UnityEngine;

namespace LiteGame.Battle.Hud.Presentation.Crosshair
{
    /// <summary>
    /// 狙击镜开镜 HUD 表现组件：订阅 Match EventBus 的 <see cref="BattleScopeStateSignal"/>，
    /// 彻底解耦相机与狙击镜 UI 遮罩。
    /// </summary>
    internal sealed class BattleScopeOverlayDriver : IPresentationComponent
    {
        public PresentationPhase Phase => PresentationPhase.Hud;
        public int Order => 5;

        private readonly GameObject _rootGo;
        private readonly TMP_Text _zoomBadge;
        private bool _active;
        private int _zoom = 4;
        private bool _canSwitchZoom = true;
        private bool _disposed;

        public BattleScopeOverlayDriver(GameObject rootGo, TMP_Text zoomBadge = null)
        {
            _rootGo = rootGo;
            _zoomBadge = zoomBadge;
            if (_rootGo != null) _rootGo.SetActive(false);
            ApplyZoomText(_zoom, _canSwitchZoom);
        }

        public bool IsActive => _active;

        public void Attach(IEventBus events, SubscriptionBag subscriptions)
        {
            if (events != null && !events.IsDisposed && subscriptions != null)
                events.SubscribeSignal<BattleScopeStateSignal>(subscriptions, OnScopeStateChanged);
        }

        public void Tick(float deltaSeconds) { }

        private void OnScopeStateChanged(in BattleScopeStateSignal signal)
            => SetScopeState(signal.Active, signal.ZoomLevel, signal.CanSwitchZoom);

        public void SetScopeState(bool active, int zoomLevel, bool canSwitchZoom = true)
        {
            if (_disposed) return;
            if (_active != active)
            {
                _active = active;
                if (_rootGo != null) _rootGo.SetActive(active);
            }
            if (active && (_zoom != zoomLevel || _canSwitchZoom != canSwitchZoom))
            {
                _zoom = zoomLevel;
                _canSwitchZoom = canSwitchZoom;
                ApplyZoomText(zoomLevel, canSwitchZoom);
            }
        }

        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true;
            _active = false;
            if (_rootGo != null) _rootGo.SetActive(false);
        }

        private void ApplyZoomText(int zoomLevel, bool canSwitchZoom)
        {
            if (_zoomBadge != null)
                _zoomBadge.text = canSwitchZoom ? $"{zoomLevel}x  [滚轮切倍]" : $"{zoomLevel}x";
        }
    }
}
