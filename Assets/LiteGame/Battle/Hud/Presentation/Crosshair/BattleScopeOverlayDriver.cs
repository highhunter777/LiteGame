using System;
using TMPro;
using UnityEngine;

namespace LiteGame.Battle.Hud.Presentation.Crosshair
{
    /// <summary>
    /// 狙击镜开镜 HUD 驱动（支持固定 4x 与 4x/8x 滚轮切倍）：
    /// 仅驱动 <c>Hud_Battle.prefab</c> 内预制的圆形 Synty 狙击镜节点与倍率文本，禁止运行时自建视觉节点。
    /// </summary>
    internal sealed class BattleScopeOverlayDriver : IDisposable
    {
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
