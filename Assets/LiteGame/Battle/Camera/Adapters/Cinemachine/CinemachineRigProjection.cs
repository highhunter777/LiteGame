using UnityEngine;
using Cinemachine;

namespace LiteGame.Battle.Camera.Adapters.Cinemachine
{
    /// <summary>机位场景基准及其派生写入；解绑时原样归还 offset 与轨道轴。</summary>
    internal sealed class CinemachineRigProjection
    {
        private CinemachineVirtualCamera _main;
        private CinemachineVirtualCamera _aim;
        private Vector3 _mainFollowOffsetAtBind;   // 主 vcam 场景基准 offset
        private Vector3 _aimFollowOffsetAtBind;    // 瞄准 vcam 场景基准 offset
        private bool _hasMainFollowOffset;
        private bool _hasAimFollowOffset;
        private float _mainXAxisAtBind;            // 主 vcam 轨道轴场景基准（视角派生/还原端点）
        private float _aimXAxisAtBind;             // 瞄准 vcam 轨道轴场景基准
        private bool _hasMainXAxis;
        private bool _hasAimXAxis;
        private TpsCameraRigTuning _mainRig;       // 主 vcam 的机位调参（俯仰弧跟随/枢轴/下限；场景单源）
        private float _aimForwardDelta;            // 主/瞄准场景基座的 z 差（ADS 沿主视线前移距离）


        internal void CaptureMain(CinemachineVirtualCamera main)
        {
            _main = main;
            _hasMainFollowOffset = TryReadFollowOffset(_main, out _mainFollowOffsetAtBind);
            _hasMainXAxis = TryReadOrbitHeading(_main, out _mainXAxisAtBind);
            _mainRig = _main.GetComponent<TpsCameraRigTuning>();
        }

        internal void ResetAim(CinemachineVirtualCamera aim)
        {
            _aim = aim;
            _hasAimFollowOffset = false;
            _aimForwardDelta = 0f;
        }

        internal void CaptureAim(CinemachineVirtualCamera aim)
        {
            _aim = aim;
            if (_hasAimFollowOffset) return;
            _hasAimFollowOffset = TryReadFollowOffset(_aim, out _aimFollowOffsetAtBind);
            _hasAimXAxis = TryReadOrbitHeading(_aim, out _aimXAxisAtBind);
            _aimForwardDelta = _hasMainFollowOffset
                ? Mathf.Max(0f, _aimFollowOffsetAtBind.z - _mainFollowOffsetAtBind.z)
                : 0f;
        }

        internal void Apply(bool hasFocus, float yaw, float pitch, bool shoulderLeft,
            bool aiming, bool hasAimPoint, in Vector3 aimPoint, Transform target)
        {
            if (!hasFocus) return;
            float yawDegrees = TpsCameraMath.PovHorizontalDegrees(yaw);
            ApplyPovAndYaw(_main, yawDegrees, pitch);
            ApplyPovAndYaw(_aim, yawDegrees, pitch);

            if (!_hasMainFollowOffset || _main == null || ReferenceEquals(_main, null)) return;
            Vector3 mainOffset = ResolveMainOffset(pitch, shoulderLeft);
            ApplyFollowOffset(_main, mainOffset);
            if (_aim == null || ReferenceEquals(_aim, null) || !_hasAimFollowOffset) return;
            ApplyFollowOffset(_aim, ResolveAimOffset(mainOffset, yaw, pitch, aiming, hasAimPoint, aimPoint, target));
        }

        private void ApplyPovAndYaw(CinemachineVirtualCamera vcam, float yawDegrees, float pitch)
        {
            if (vcam == null || ReferenceEquals(vcam, null)) return;
            CinemachineOrbitalTransposer orbital = vcam.GetCinemachineComponent<CinemachineOrbitalTransposer>();
            if (orbital != null && !ReferenceEquals(orbital, null)) orbital.m_XAxis.Value = yawDegrees;

            CinemachinePOV pov = vcam.GetCinemachineComponent<CinemachinePOV>();
            if (pov != null && !ReferenceEquals(pov, null))
            {
                pov.m_HorizontalAxis.Value = yawDegrees;
                pov.m_VerticalAxis.Value = TpsCameraMath.PovVerticalDegrees(pitch);
            }
        }

        private static void ApplyFollowOffset(CinemachineVirtualCamera vcam, in Vector3 offset)
        {
            if (vcam == null || ReferenceEquals(vcam, null)) return;
            CinemachineOrbitalTransposer orbital = vcam.GetCinemachineComponent<CinemachineOrbitalTransposer>();
            if (orbital == null || ReferenceEquals(orbital, null)) return;
            orbital.m_FollowOffset = offset;
        }

        private Vector3 ResolveMainOffset(float pitch, bool shoulderLeft)
        {
            Vector3 offset = _mainFollowOffsetAtBind;
            offset.x = (shoulderLeft ? -1f : 1f) * Mathf.Abs(offset.x);   // 肩偏镜像（宽度归场景）
            if (_mainRig == null) return offset;

            Vector2 arm = TpsCameraMath.PitchArm(
                pitch, _mainRig.PitchFollow,
                offset.y - _mainRig.PivotHeight, offset.z);
            offset.y = _mainRig.PivotHeight + arm.x;
            offset.z = arm.y;
            offset.y = Mathf.Max(offset.y, _mainRig.MinBoomHeight);
            return offset;
        }

        private Vector3 ResolveAimOffset(in Vector3 mainOffset, float yaw, float pitch, bool aiming,
            bool hasAimPoint, in Vector3 aimPoint, Transform target)
        {
            float forward = _aimForwardDelta;
            if (aiming && hasAimPoint && target != null && !ReferenceEquals(target, null))
            {
                Vector3 viewWorld = Quaternion.Euler(
                    0f, TpsCameraMath.PovHorizontalDegrees(yaw), 0f)
                    * TpsCameraMath.ViewDirection(pitch);
                float distance = Vector3.Dot(aimPoint - target.position, viewWorld);
                forward = AimOffsetCurve.Z(Mathf.Max(0f, distance), forward);
            }
            return mainOffset + TpsCameraMath.ViewDirection(pitch) * forward;
        }

        internal void Restore()
        {
            RestoreFollowOffset(_main, _hasMainFollowOffset, _mainFollowOffsetAtBind);
            RestoreFollowOffset(_aim, _hasAimFollowOffset, _aimFollowOffsetAtBind);
            RestoreOrbitHeading(_main, _hasMainXAxis, _mainXAxisAtBind);
            RestoreOrbitHeading(_aim, _hasAimXAxis, _aimXAxisAtBind);
            _hasMainFollowOffset = false;
            _hasAimFollowOffset = false;
            _hasMainXAxis = false;
            _hasAimXAxis = false;
        }

        internal void Clear()
        {
            _main = null;
            _aim = null;
            _mainRig = null;
            _aimForwardDelta = 0f;
        }

        private static void RestoreFollowOffset(CinemachineVirtualCamera vcam, bool hasOffset, in Vector3 sceneOffset)
        {
            if (!hasOffset || vcam == null || ReferenceEquals(vcam, null)) return;
            CinemachineTransposer transposer = vcam.GetCinemachineComponent<CinemachineTransposer>();
            if (transposer == null || ReferenceEquals(transposer, null)) return;
            transposer.m_FollowOffset = sceneOffset;
        }

        private static bool TryReadOrbitHeading(CinemachineVirtualCamera vcam, out float heading)
        {
            heading = 0f;
            if (vcam == null || ReferenceEquals(vcam, null)) return false;
            CinemachineOrbitalTransposer orbital = vcam.GetCinemachineComponent<CinemachineOrbitalTransposer>();
            if (orbital == null || ReferenceEquals(orbital, null)) return false;
            heading = orbital.m_XAxis.Value;
            return true;
        }

        private static void RestoreOrbitHeading(CinemachineVirtualCamera vcam, bool hasHeading, float sceneHeading)
        {
            if (!hasHeading || vcam == null || ReferenceEquals(vcam, null)) return;
            CinemachineOrbitalTransposer orbital = vcam.GetCinemachineComponent<CinemachineOrbitalTransposer>();
            if (orbital == null || ReferenceEquals(orbital, null)) return;
            orbital.m_XAxis.Value = sceneHeading;
        }

        private static bool TryReadFollowOffset(CinemachineVirtualCamera vcam, out Vector3 offset)
        {
            offset = default;
            if (vcam == null || ReferenceEquals(vcam, null)) return false;
            CinemachineTransposer transposer = vcam.GetCinemachineComponent<CinemachineTransposer>();
            if (transposer == null || ReferenceEquals(transposer, null)) return false;
            offset = transposer.m_FollowOffset;
            return true;
        }
    }
}
