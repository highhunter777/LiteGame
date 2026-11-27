using LiteSim.Combat.Shooting;
using LiteSim.Determinism;
using LiteSim.Map;
using UnityEngine;

namespace LiteGame.Battle.Combat.Characters.Presentation.Drivers.Grip
{
    /// <summary>
    /// 贴墙程序化收枪 / 抬枪驱动（Wall Block / High-Ready）：
    /// 基于单一障碍源 <see cref="MapData"/> 从胸肩沿枪口方向做 3 射线扫检，
    /// 靠近墙体时平滑后缩并抬枪防枪管穿墙；同时按俯仰角补少量前推，防大俯仰时枪托穿肩/长发。
    /// </summary>
    internal sealed class WeaponWallPullback
    {
        private const float ClearanceMargin = 0.14f;
        private const float PullbackRange = 0.30f;
        private const float LateralProbeOffset = 0.055f;
        private const float BlendInSpeed = 14f;
        private const float BlendOutSpeed = 8f;
        private const float MaxPullBackZ = 0.16f;
        private const float MaxShiftOutX = 0.03f;
        private const float MaxLiftY = 0.08f;
        private const float MaxHighReadyPitchDeg = 68f;
        private const float MaxHighReadyYawDeg = 16f;
        private const float MaxPitchClearancePushZ = 0.025f;

        private bool _hasMap;
        private MapData _map;
        private float _current;

        /// <summary>当前贴墙收枪权重（0 = 正常持枪，1 = 完全抬枪收起）。</summary>
        public float Weight => _current;

        public void SetMap(MapData map)
        {
            if (map != null)
            {
                _map = map;
                _hasMap = true;
            }
            else
            {
                _map = null;
                _hasMap = false;
                _current = 0f;
            }
        }

        public void Reset() => _current = 0f;

        /// <summary>
        /// 在 <c>LateUpdate</c> 胸腔俯仰与枪口对齐后评估贴墙距离，并将收枪与大俯仰避肩偏移叠加到 <paramref name="weaponRoot"/>。
        /// </summary>
        public void Apply(Transform originBone, Transform weaponRoot, Transform muzzle,
            float cameraPitchDeg, bool allowWallPullback, float dt)
        {
            if (weaponRoot == null) return;

            float target = 0f;
            if (allowWallPullback && _hasMap && originBone != null && muzzle != null)
            {
                Vector3 origin = originBone.position + Vector3.up * 0.06f;
                Vector3 dir = muzzle.forward;
                if (dir.sqrMagnitude > 1e-6f)
                {
                    dir.Normalize();
                    float barrelLen = Mathf.Clamp(Vector3.Dot(muzzle.position - origin, dir), 0.35f, 1.15f);
                    float required = barrelLen + ClearanceMargin;
                    float hitT = ProbeClosestObstacle(origin, dir, weaponRoot.right, required);
                    if (hitT < required)
                        target = Mathf.Clamp01((required - hitT) / PullbackRange);
                }
            }

            float clampedDt = Mathf.Clamp(dt, 0f, 0.05f);
            float speed = target > _current ? BlendInSpeed : BlendOutSpeed;
            _current = clampedDt > 0f
                ? Mathf.MoveTowards(_current, target, speed * clampedDt)
                : target;

            // 大俯仰角轻度前推补偿，避免低头/抬头时枪托插进肩颈与后背长发。
            float pitchClearanceZ = Mathf.Clamp01(Mathf.Abs(cameraPitchDeg) / 45f) * MaxPitchClearancePushZ;
            if (_current <= 0.0001f && pitchClearanceZ <= 0.0001f) return;

            float highReady = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.15f, 0.90f, _current));
            Vector3 localOffset = new Vector3(
                MaxShiftOutX * _current,
                MaxLiftY * highReady,
                pitchClearanceZ - MaxPullBackZ * _current);
            Quaternion localRot = Quaternion.Euler(
                -MaxHighReadyPitchDeg * highReady,
                -MaxHighReadyYawDeg * highReady,
                0f);

            // 偏移在武器自身坐标系内叠加（武器父节点可能是胸腔枢轴或右手挂点）。
            weaponRoot.position += weaponRoot.rotation * localOffset;
            weaponRoot.rotation = weaponRoot.rotation * localRot;
        }

        private float ProbeClosestObstacle(Vector3 origin, Vector3 dir, Vector3 lateral, float maxDist)
        {
            float best = maxDist;
            var simDir = new SimVector3(dir.x, dir.y, dir.z);

            TryRay(origin, simDir, ref best);
            if (lateral.sqrMagnitude > 1e-4f)
            {
                Vector3 side = lateral.normalized * LateralProbeOffset;
                TryRay(origin + side, simDir, ref best);
                TryRay(origin - side, simDir, ref best);
            }
            return best;
        }

        private void TryRay(Vector3 origin, SimVector3 simDir, ref float best)
        {
            var simOrigin = new SimVector3(origin.x, origin.y, origin.z);
            if (SimRaycast.RaycastObstacles(in _map, in simOrigin, in simDir, best, out float t) && t < best)
                best = t;
        }
    }
}
