using LiteGame.Battle.Combat.Characters.Presentation.Drivers.Aim;
using LiteFramework.Core.Logging;
using UnityEngine;

namespace LiteGame.Battle.Combat.Characters.Presentation.Drivers.Grip
{
    /// <summary>
    /// 单个槽位的武器相关约束三件套（持枪 / 俯仰 / 枪口对齐）。
    /// </summary>
    internal readonly struct SlotWeaponConstraints
    {
        public readonly WeaponGripConstraint Grip;
        public readonly AimPitchPostureDriver Posture;
        public readonly WeaponAimConstraint WeaponAim;

        private SlotWeaponConstraints(WeaponGripConstraint grip, AimPitchPostureDriver posture,
            WeaponAimConstraint weaponAim)
        {
            Grip = grip;
            Posture = posture;
            WeaponAim = weaponAim;
        }

        /// <summary>
        /// 按视图骨架建立三项约束：动态挂点模式走右手 Socket，不依赖 grip.bin；旧模型模式按 grip.bin 解析。
        /// </summary>
        public static SlotWeaponConstraints Create(Animator animator, WeaponGripCatalog catalog,
            int slot, GameObject view, ref bool warnedMissingCatalog, bool hasWeaponSocket = false)
        {
            if (hasWeaponSocket)
            {
                AimPitchPostureDriver socketPosture = new AimPitchPostureDriver(animator);
                if (!socketPosture.IsValid) socketPosture = null;

                WeaponAimConstraint socketAim = new WeaponAimConstraint(animator);
                return new SlotWeaponConstraints(null, socketPosture, socketAim);
            }

            if (catalog == null)
            {
                if (!warnedMissingCatalog)
                {
                    warnedMissingCatalog = true;
                    Log.Warning($"grip.bin 未装载：view「{view.name}」——换弹期枪由片段曲线驱动，"
                        + "俯仰姿态/枪口对齐一并跳过（持枪约束降级）", LogTag.Anim);
                }
                return default;
            }

            WeaponGripConstraint grip = new WeaponGripConstraint(animator, catalog);
            if (!grip.IsValid)
            {
                Log.Warning($"slot {slot} 持枪骨路径在骨架上不存在"
                    + $"：view「{view.name}」——换弹期枪将完全由片段曲线驱动", LogTag.Anim);
                grip = null;
            }

            AimPitchPostureDriver posture = new AimPitchPostureDriver(animator, catalog);
            if (!posture.IsValid)
            {
                Log.Warning($"slot {slot} 人形 Chest 骨映射缺失：view「{view.name}」——俯仰姿态不生效", LogTag.Anim);
                posture = null;
            }

            WeaponAimConstraint weaponAim = new WeaponAimConstraint(animator, catalog);
            if (!weaponAim.IsValid)
            {
                Log.Warning($"slot {slot} 枪骨/Muzzle 缺失：view「{view.name}」——ADS 枪口对齐不生效", LogTag.Anim);
                weaponAim = null;
            }

            return new SlotWeaponConstraints(grip, posture, weaponAim);
        }
    }
}
