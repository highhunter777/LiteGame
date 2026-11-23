using LiteGame.App.Contracts.Diagnostics;
using LiteGame.Battle.World.Camera.Presentation.Adapters.Cinemachine;
using System;
using LiteFramework.Core.Logging;
using LiteFramework.Adapters.Unity.Objects;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace LiteGame.Battle.World.Camera.Presentation
{
    /// <summary>Owns the camera service and the fallback camera created when the scene has no MainCamera.</summary>
    public sealed class ClientCamera : IDisposable
    {
        private GameObject _fallback;

        public ClientCamera()
        {
            try
            {
                if (UnityEngine.Camera.main == null)
                {
                    Log.Warning($"[Camera] 场景[{SceneManager.GetActiveScene().name}]无 MainCamera——"
                        + "已建默认相机兜底（构图/跟随全缺，请补场景资产）", GameLogTags.Camera);
                    _fallback = new GameObject("[MainCamera]");
                    _fallback.AddComponent<UnityEngine.Camera>();
                    _fallback.tag = "MainCamera";
                }

                Service = new CinemachineCameraService();
                if (Service is IRenderCameraSource source && !source.HasCamera)
                    Log.Info($"[Camera] 启动场景暂无虚拟相机：{source.LastResolveReason}——"
                        + "切到配了 vcam 的场景后会自动接线（相机配置归场景）", GameLogTags.Camera);
            }
            catch
            {
                Dispose();
                throw;
            }
        }

        public ICameraService Service { get; private set; }

        public void Dispose()
        {
            var service = Service;
            var fallback = _fallback;
            Service = null;
            _fallback = null;
            try { service?.Shutdown(); }
            finally { if (fallback != null) UnityObjects.Destroy(fallback); }
        }
    }
}
