using LiteGame.Battle.Combat.Characters.Presentation.Combat.Blend;
using UnityEngine;

namespace LiteGame.Battle.Combat.Characters.Presentation.Drivers.Aim
{
    /// <summary>每槽视图位移测量；保持现有本地/快照速度滤波与四向方向滤波。</summary>
    internal sealed class CharacterMotionTracker
    {
        private const float SnapshotSpeedSmoothSharpness = 12f;
        private const float LocalSpeedSmoothSharpness = 20f;
        private const float MoveDirSmoothSharpness = 14f;
        private const float SnapSpeedThreshold = 12f;

        private Vector3 _lastPos;
        private bool _hasPos;
        private bool _movingLatch;
        private float _smoothedSpeed;
        private bool _hasSmoothedSpeed;
        private Vector3 _smoothedDir;
        private bool _hasSmoothedDir;

        internal void Remember(Vector3 position)
        {
            _lastPos = position;
            _hasPos = true;
        }

        internal bool TryMeasure(Vector3 position, Quaternion rotation, float dt, bool snapshotDriven,
            out float measured, out bool moving, out float angle)
        {
            measured = 0f;
            moving = false;
            angle = 0f;
            if (!_hasPos || dt <= 0f) return false;
            float measuredSpeed = MeasureSpeed(position, dt, out Vector3 moveDir);
            float speed = measuredSpeed;

            // 位移测速包含和解/插值修正；本地与快照各用现行锐度。
            float sharpness = snapshotDriven ? SnapshotSpeedSmoothSharpness : LocalSpeedSmoothSharpness;
            if (measuredSpeed > SnapSpeedThreshold)
            {
                _smoothedSpeed = 0f;             // 瞬移/复活硬切：本帧按 0 计（不计入步态）
                _hasSmoothedSpeed = true;
            }
            else if (!_hasSmoothedSpeed)
            {
                _smoothedSpeed = measuredSpeed;
                _hasSmoothedSpeed = true;
            }
            else
            {
                _smoothedSpeed = Mathf.Lerp(_smoothedSpeed, measuredSpeed,
                    1f - Mathf.Exp(-sharpness * dt));
            }
            speed = _smoothedSpeed;

            _movingLatch = LocomotionBlendMath.UpdateLatch(_movingLatch, speed);   // 锁存公式单源

            // 四向权重使用平滑方向；无位移时保留最近方向。
            Vector3 smoothDir = moveDir;
            if (moveDir != Vector3.zero)
            {
                if (!_hasSmoothedDir) { _smoothedDir = moveDir; _hasSmoothedDir = true; }
                else
                {
                    _smoothedDir = Vector3.Lerp(_smoothedDir, moveDir,
                        1f - Mathf.Exp(-MoveDirSmoothSharpness * dt));
                }
                float len = _smoothedDir.magnitude;
                smoothDir = len > 1e-4f ? _smoothedDir / len : moveDir;   // 归一（插值会缩短）
            }
            else if (_hasSmoothedDir)
            {
                smoothDir = _smoothedDir;
            }

            measured = speed;
            moving = _movingLatch;
            angle = smoothDir == Vector3.zero
                ? 0f : Vector3.SignedAngle(rotation * Vector3.forward, smoothDir, Vector3.up);
            return true;
        }

        private float MeasureSpeed(Vector3 pos, float dt, out Vector3 dir)
        {
            float dx = pos.x - _lastPos.x;
            float dz = pos.z - _lastPos.z;
            float len = Mathf.Sqrt(dx * dx + dz * dz);
            dir = len > 1e-5f ? new Vector3(dx / len, 0f, dz / len) : Vector3.zero;
            return len / dt;
        }
    }
}
