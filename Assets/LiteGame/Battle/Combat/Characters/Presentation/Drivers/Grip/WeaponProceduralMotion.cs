using LiteGame.Battle.Combat.Weapons.Presentation;
using UnityEngine;

namespace LiteGame.Battle.Combat.Characters.Presentation.Drivers.Grip
{
    /// <summary>
    /// 单把武器的程序化开火微动：整枪后坐阻尼弹簧（后退 + 上跳）+ 活动子部件往复（步枪 <c>Bolt</c> / 霰弹 <c>Pump</c>）。
    /// 不依赖任何武器 Animator 资产；切枪或离场时 <see cref="Reset"/> 归零复位。
    /// </summary>
    internal sealed class WeaponProceduralMotion
    {
        private const float RecoilStiffness = 180f;
        private const float RecoilDamping = 20f;
        private const float BoltDuration = 0.085f;
        private const float PumpDelay = 0.07f;
        private const float PumpDuration = 0.28f;

        private Transform _weaponRoot;
        private Transform _movingPart;
        private Vector3 _partRestLocalPos;
        private bool _isPump;
        private float _recoilBackMax;
        private float _recoilPitchMax;
        private float _partTravel;

        private float _recoilOffset;
        private float _recoilVelocity;
        private float _partTimer = -1f;
        private float _reloadPartCycle;

        /// <summary>当前帧后坐弹簧对应的武器基准局部位置（供 LateUpdate 贴墙收枪在其上叠加而不累乘）。</summary>
        public Vector3 BaseLocalPosition { get; private set; }

        /// <summary>当前帧后坐弹簧对应的武器基准局部旋转。</summary>
        public Quaternion BaseLocalRotation { get; private set; } = Quaternion.identity;

        public void Bind(Transform weaponRoot, in WeaponVisualSpec spec)
        {
            Reset();
            _weaponRoot = weaponRoot;
            _recoilBackMax = spec.RecoilBack;
            _recoilPitchMax = spec.RecoilPitchDeg;
            _partTravel = spec.PartTravel;
            _movingPart = null;
            _isPump = false;

            if (weaponRoot == null) return;

            Transform pump = FindDeep(weaponRoot, "Pump");
            if (pump != null)
            {
                _movingPart = pump;
                _partRestLocalPos = pump.localPosition;
                _isPump = true;
                return;
            }

            Transform bolt = FindDeep(weaponRoot, "Bolt") ?? FindDeep(weaponRoot, "Slide");
            if (bolt != null)
            {
                _movingPart = bolt;
                _partRestLocalPos = bolt.localPosition;
                _isPump = false;
            }
        }

        public void OnFire()
        {
            if (_weaponRoot == null) return;
            _recoilOffset = Mathf.Min(1.25f, _recoilOffset + 0.85f);
            _recoilVelocity = Mathf.Min(8f, _recoilVelocity + 4.5f);
            if (_movingPart != null && _partTravel > 0f)
                _partTimer = 0f;
        }

        public void SetReloadPartCycle(float normalized01)
        {
            _reloadPartCycle = Mathf.Clamp01(normalized01);
        }

        public void Tick(float dt)
        {
            if (_weaponRoot == null || dt <= 0f) return;
            float clampedDt = Mathf.Min(dt, 0.05f);

            // 二阶弹簧阻尼回弹：x'' = -k*x - c*x'
            float accel = -RecoilStiffness * _recoilOffset - RecoilDamping * _recoilVelocity;
            _recoilVelocity += accel * clampedDt;
            _recoilOffset += _recoilVelocity * clampedDt;
            if (Mathf.Abs(_recoilOffset) < 0.0005f && Mathf.Abs(_recoilVelocity) < 0.005f)
            {
                _recoilOffset = 0f;
                _recoilVelocity = 0f;
            }

            float clamped = Mathf.Clamp(_recoilOffset, -0.15f, 1.35f);
            // 只产出后坐基准位姿，由 LateUpdate 武器摆放统一叠加（避免 Update 期把武器写回父节点原点）。
            BaseLocalPosition = new Vector3(0f, 0f, -clamped * _recoilBackMax);
            BaseLocalRotation = Quaternion.Euler(-clamped * _recoilPitchMax, 0f, 0f);

            if (_movingPart != null)
            {
                float cycle = 0f;
                if (_partTimer >= 0f)
                {
                    _partTimer += clampedDt;
                    float fireCycle = EvaluatePartCycle(_partTimer);
                    if (fireCycle < 0f)
                        _partTimer = -1f;
                    else
                        cycle = fireCycle;
                }
                if (!_isPump && _reloadPartCycle > cycle)
                    cycle = _reloadPartCycle;

                // VOL.1 Visual 绕 Y 轴翻转 180°，子件自身局部 +Z 指向枪托后方。
                _movingPart.localPosition = cycle > 0.0001f
                    ? _partRestLocalPos + new Vector3(0f, 0f, cycle * _partTravel)
                    : _partRestLocalPos;
            }
        }

        public void Reset()
        {
            _recoilOffset = 0f;
            _recoilVelocity = 0f;
            _partTimer = -1f;
            _reloadPartCycle = 0f;
            BaseLocalPosition = Vector3.zero;
            BaseLocalRotation = Quaternion.identity;
            if (_movingPart != null)
                _movingPart.localPosition = _partRestLocalPos;
        }

        private float EvaluatePartCycle(float elapsed)
        {
            if (_isPump)
            {
                if (elapsed < PumpDelay) return 0f;
                float t = (elapsed - PumpDelay) / PumpDuration;
                if (t >= 1f) return -1f;
                return Mathf.Sin(t * Mathf.PI);
            }

            float boltT = elapsed / BoltDuration;
            if (boltT >= 1f) return -1f;
            return Mathf.Sin(boltT * Mathf.PI);
        }

        private static Transform FindDeep(Transform root, string name)
        {
            for (int i = 0; i < root.childCount; i++)
            {
                Transform child = root.GetChild(i);
                if (child.name == name) return child;
                Transform found = FindDeep(child, name);
                if (found != null) return found;
            }
            return null;
        }
    }
}
