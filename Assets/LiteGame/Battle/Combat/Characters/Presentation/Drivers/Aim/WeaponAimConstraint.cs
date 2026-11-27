using System;
using UnityEngine;


namespace LiteGame.Battle.Combat.Characters.Presentation.Drivers.Aim
{
    /// <summary>
    /// 瞄准枪口对齐（TPS **ADS / 腰射**的上半身姿态修正）：把枪口前向指向准心世界点， 但**旋转施加在胸腔 + 根级枪骨这一对刚体上**——手是胸腔子骨，跟着一起转。
    /// </summary>
    public sealed class WeaponAimConstraint
    {
        /// <summary>ADS 单帧最大修正角（度）。</summary>
        public const float MaxAdsCorrectionDegrees = 35f;

        /// <summary>腰射单帧最大修正角（度）——FireIdle 比 AimIdle 低，允许更大的抬枪量。</summary>
        public const float MaxHipCorrectionDegrees = 45f;

        private const int AlignmentIterations = 2;

        private readonly Transform _chest;
        private readonly Transform _weapon;
        private Transform _muzzle;

        /// <summary>Chest 与当前激活枪口 Muzzle 都解析到才可用（灰盒/异形 Rig 显性跳过）。</summary>
        public bool IsValid => _chest != null && _muzzle != null;

        /// <summary>已实际修正的帧数（诊断/测试读值；非射击语境恒 0）。</summary>
        public int AppliedFrames { get; private set; }

        /// <summary>构造：枪骨路径取自 <paramref name="catalog"/>（grip.bin 数据产物）。
        /// catalog 必填（null 抛 <see cref="ArgumentNullException"/>）。</summary>
        public WeaponAimConstraint(Animator animator, WeaponGripCatalog catalog)
        {
            if (catalog == null) throw new ArgumentNullException(nameof(catalog));
            if (animator == null || animator.avatar == null) return;
            _chest = animator.GetBoneTransform(HumanBodyBones.Chest);
            _weapon = animator.transform.Find(catalog.WeaponPath);
            _muzzle = FindDeep(animator.transform, "Muzzle");
        }

        /// <summary>动态挂点模式构造：武器挂在 Chest 子孙（如 hand_r/Socket_Weapon）下，由运行期动态注入当前武器 Muzzle。</summary>
        public WeaponAimConstraint(Animator animator)
        {
            if (animator == null || animator.avatar == null) return;
            _chest = animator.GetBoneTransform(HumanBodyBones.Chest);
            _muzzle = FindDeep(animator.transform, "Muzzle");
        }

        /// <summary>切枪或武器挂载就绪时更新当前激活枪口。</summary>
        public void SetActiveMuzzle(Transform muzzle)
        {
            _muzzle = muzzle;
        }

        /// <summary>瞄准/开火语境下把枪口前向对齐到 <paramref name="aimPoint"/>；<paramref name="weight"/> 控制平滑混合权重（0..1）。</summary>
        public bool Update(bool aiming, bool firing, Vector3 aimPoint, float weight = 1f)
        {
            if (!IsValid) return false;
            float w = Mathf.Clamp01(weight);
            if ((!aiming && !firing) || w <= 0.0001f) return true;

            float maxCorrection = aiming ? MaxAdsCorrectionDegrees : MaxHipCorrectionDegrees;
            float remainingBudget = maxCorrection;
            Vector3 pivot = _chest.position;

            // 2 次刚体迭代：胸腔绕枢轴转动会引起枪口平移，第二次迭代消除枢轴偏移残余，让枪管精确指向 aimPoint。
            for (int iter = 0; iter < AlignmentIterations && remainingBudget > 0.05f; iter++)
            {
                Vector3 toTarget = aimPoint - _muzzle.position;
                if (toTarget.sqrMagnitude < 1e-6f) break;

                Quaternion delta = Quaternion.FromToRotation(_muzzle.forward, toTarget.normalized);
                float angle = Quaternion.Angle(Quaternion.identity, delta);
                if (angle < 0.05f) break;
                if (angle > remainingBudget)
                {
                    delta = Quaternion.RotateTowards(Quaternion.identity, delta, remainingBudget);
                    remainingBudget = 0f;
                }
                else
                {
                    remainingBudget -= angle;
                }

                if (w < 0.999f)
                    delta = Quaternion.Slerp(Quaternion.identity, delta, w);

                // 胸腔与枪骨同刚体：Chest 绕自身枢轴转，枪骨绕同一枢轴平移+旋转；手是 Chest 子骨，
                // 因此握持关系保持。枪骨若已是 Chest 子级则只转 Chest（避免二次旋转）。
                _chest.rotation = delta * _chest.rotation;
                if (_weapon != null && !_weapon.IsChildOf(_chest))
                {
                    _weapon.rotation = delta * _weapon.rotation;
                    _weapon.position = pivot + delta * (_weapon.position - pivot);
                }
            }

            AppliedFrames++;
            return true;
        }

        private static Transform FindDeep(Transform root, string name)
        {
            if (root.name == name) return root;
            for (int i = 0; i < root.childCount; i++)
            {
                Transform found = FindDeep(root.GetChild(i), name);
                if (found != null) return found;
            }
            return null;
        }
    }
}
