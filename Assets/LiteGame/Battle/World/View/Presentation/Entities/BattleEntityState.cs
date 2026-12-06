using LiteMath;
using LiteGame.Battle.World.View.Presentation.Reconcile;
using System;
using LiteSim;
using LiteSim.Weapon;
using LiteSim.Action;
using LiteSim.Pipeline;
using LiteSim.World;
using LiteSync.Snapshot;
using UnityEngine;

namespace LiteGame.Battle.World.View.Presentation.Entities
{
    /// <summary>
    /// 表现层事实读口：本地取预测态、远端取渲染帧快照；槽位越界/首快照未到/槽位不在场一律 false。
    /// 只读 Sim，不写任何判定状态。
    /// </summary>
    internal sealed class BattleEntityState
    {
        private readonly WorldState _sim;
        private readonly SnapshotInterpolationBuffer _snapshots;
        private readonly WeaponCatalog _weapons;
        private readonly Func<long> _localEntityId;
        private readonly Func<float> _snapDistance;

        public BattleEntityState(WorldState sim, SnapshotInterpolationBuffer snapshots, WeaponCatalog weapons,
            Func<long> localEntityId, Func<float> snapDistance)
        {
            _sim = sim ?? throw new ArgumentNullException(nameof(sim));
            _snapshots = snapshots ?? throw new ArgumentNullException(nameof(snapshots));
            _weapons = weapons ?? throw new ArgumentNullException(nameof(weapons));
            _localEntityId = localEntityId ?? throw new ArgumentNullException(nameof(localEntityId));
            _snapDistance = snapDistance ?? throw new ArgumentNullException(nameof(snapDistance));
        }

        public bool IsLocalSlot(int slotIndex)
            => _localEntityId() != 0 && _sim.TryResolve(_localEntityId(), out int localSlot) && localSlot == slotIndex;

        public bool IsAiming(int slotIndex)
        {
            if (!TryGetFactSource(slotIndex, out bool isLocal, out WorldSnapshot snapshot)) return false;
            return isLocal
                ? (_sim.Entities[slotIndex].Flags & EntityFlags.Aiming) != 0u
                : (snapshot.Entities[slotIndex].Flags & EntityFlags.Aiming) != 0u;
        }

        public bool IsFireStance(int slotIndex)
        {
            if (!TryGetFactSource(slotIndex, out bool isLocal, out WorldSnapshot snapshot)) return false;
            return isLocal
                ? _sim.Entities[slotIndex].FireStanceFrames > 0
                : snapshot.Entities[slotIndex].FireStanceFrames > 0;
        }

        public bool IsDead(int slotIndex)
        {
            if (!TryGetFactSource(slotIndex, out bool isLocal, out WorldSnapshot snapshot)) return false;
            return isLocal
                ? _sim.Entities[slotIndex].Hp <= 0
                : snapshot.Entities[slotIndex].Hp <= 0;
        }

        public bool IsGrounded(int slotIndex)
        {
            if (!TryGetFactSource(slotIndex, out bool isLocal, out WorldSnapshot snapshot)) return true;
            return isLocal
                ? (_sim.Entities[slotIndex].Flags & EntityFlags.Airborne) == 0u
                : (snapshot.Entities[slotIndex].Flags & EntityFlags.Airborne) == 0u;
        }

        public bool IsClimbing(int slotIndex)
        {
            if (!TryGetFactSource(slotIndex, out bool isLocal, out WorldSnapshot snapshot)) return false;
            return isLocal
                ? (_sim.Entities[slotIndex].Flags & EntityFlags.Climbing) != 0u
                : (snapshot.Entities[slotIndex].Flags & EntityFlags.Climbing) != 0u;
        }

        public float VerticalSpeed(int slotIndex)
        {
            if (!TryGetFactSource(slotIndex, out bool isLocal, out WorldSnapshot snapshot)) return 0f;
            return isLocal
                ? _sim.Entities[slotIndex].Vel.Y
                : snapshot.Entities[slotIndex].Vel.Y;
        }

        public int MeleeActionId(int slotIndex)
        {
            if (!TryGetFactSource(slotIndex, out bool isLocal, out WorldSnapshot snapshot)) return ActionIds.None;
            int actionId = isLocal
                ? _sim.Actions[slotIndex * SimConstants.ActionSlotsPerEntity].ActionId
                : snapshot.Entities[slotIndex].ActionId;
            return ActionIds.IsMeleeAttack(actionId) ? actionId : ActionIds.None;
        }

        public bool IsProtected(int slotIndex)
        {
            if (!TryGetFactSource(slotIndex, out bool isLocal, out WorldSnapshot snapshot)) return false;
            return isLocal
                ? _sim.Frame < _sim.Entities[slotIndex].InvulnerableUntilFrame
                : snapshot.Frame < snapshot.Entities[slotIndex].InvulnerableUntilFrame;
        }

        public bool TryGetLifeStartFrame(int slotIndex, out int lifeStartFrame)
        {
            lifeStartFrame = 0;
            if (!TryGetFactSource(slotIndex, out bool isLocal, out WorldSnapshot snapshot)) return false;
            lifeStartFrame = isLocal
                ? _sim.Entities[slotIndex].LifeStartFrame
                : snapshot.Entities[slotIndex].LifeStartFrame;
            return true;
        }

        public bool TryGetRenderPosition(int slotIndex, out SimVector3 position)
            => _snapshots.TryGetRenderPosition(_sim, slotIndex, _snapDistance(), out position);

        public bool IsReloading(int slotIndex)
        {
            if (!TryGetFactSource(slotIndex, out bool isLocal, out WorldSnapshot snapshot)) return false;

            if (isLocal)
            {
                int sel = _sim.Entities[slotIndex].SelectedWeapon;
                if (sel < 0 || sel >= SimConstants.WeaponSlotsPerEntity) return false;
                return _sim.Weapons[slotIndex * SimConstants.WeaponSlotsPerEntity + sel].State
                    == WeaponPhase.Reloading;   // lint-allow R3（枚举判等，非浮点精度比较）
            }

            return snapshot.Entities[slotIndex].ActionId == ActionIds.Reload;   // lint-allow R3（整型判等）
        }

        public bool IsSwitchingWeapon(int slotIndex)
        {
            if (!TryGetFactSource(slotIndex, out bool isLocal, out WorldSnapshot snapshot)) return false;

            if (isLocal)
            {
                int sel = _sim.Entities[slotIndex].SelectedWeapon;
                if (sel < 0 || sel >= SimConstants.WeaponSlotsPerEntity) return false;
                return _sim.Weapons[slotIndex * SimConstants.WeaponSlotsPerEntity + sel].State
                    == WeaponPhase.Switching;   // lint-allow R3（枚举判等，非浮点精度比较）
            }

            return snapshot.Entities[slotIndex].ActionId == ActionIds.SwitchWeapon;   // lint-allow R3（整型判等）
        }

        public bool IsInFireCooldown(int slotIndex)
        {
            if (!IsLocalSlot(slotIndex)) return false;
            if (!WeaponSystem.IsEquipped(_sim, slotIndex, _weapons, out _, out int wi)) return false;
            return _sim.Frame < _sim.Weapons[wi].NextFireFrame;
        }

        public bool TryGetSpreadDegrees(int slotIndex, out float degrees)
        {
            degrees = 0f;
            if (slotIndex < 0 || slotIndex >= SimConstants.MaxEntities) return false;
            if (!WeaponSystem.IsEquipped(_sim, slotIndex, _weapons, out WeaponDef def, out int _))
                return false;
            degrees = def.Spread;
            return true;
        }

        /// <summary>当前动态有效散布角（度）：与 ShootingSystem 同源，含静止首发、武器定制腰射/移动/连发热度。</summary>
        public bool TryGetEffectiveSpreadDegrees(int slotIndex, out float degrees)
        {
            degrees = 0f;
            if (slotIndex < 0 || slotIndex >= SimConstants.MaxEntities) return false;
            if (!WeaponSystem.IsEquipped(_sim, slotIndex, _weapons, out WeaponDef def, out int _))
                return false;
            ref EntityState e = ref _sim.Entities[slotIndex];
            bool aiming = (e.Flags & EntityFlags.Aiming) != 0u;
            byte bloom = _sim.SpreadBloom != null ? _sim.SpreadBloom[slotIndex] : (byte)0;
            float adsProgress = aiming ? def.ResolveAdsProgress(_sim.Internals[slotIndex].AdsTransitionRemaining) : 1f;
            degrees = LiteSim.Combat.Shooting.SimSpread.ComputeEffectiveSpreadDegrees(
                in def, aiming, in e.Vel, _sim.Values.MoveSpeed, bloom,
                _sim.Values.Geometry.HipSpreadFactor, adsProgress);
            return true;
        }

        public bool TryGetReloadSeconds(int slotIndex, out float seconds)
        {
            seconds = 0f;
            if (!TryGetWeaponDef(slotIndex, out WeaponDef definition)) return false;
            seconds = (float)definition.ReloadFrames / SimConstants.TickRate;
            return seconds > 0f;
        }

        public bool TryGetSwitchSeconds(int slotIndex, out float seconds)
        {
            seconds = 0f;
            if (!TryGetWeaponDef(slotIndex, out WeaponDef definition)) return false;
            seconds = (float)definition.SwitchFrames / SimConstants.TickRate;
            return seconds > 0f;
        }

        public bool TryGetWeaponDefId(int slotIndex, out int weaponDefId)
        {
            weaponDefId = -1;
            if (!TryGetWeaponDef(slotIndex, out WeaponDef def)) return false;
            weaponDefId = def.Id;
            return true;
        }

        private bool TryGetWeaponDef(int slotIndex, out WeaponDef definition)
        {
            definition = default;
            if (!TryGetFactSource(slotIndex, out bool local, out WorldSnapshot snapshot)) return false;
            if (local)
                return WeaponSystem.IsEquipped(_sim, slotIndex, _weapons, out definition, out int _);

            int activeId = snapshot.Entities[slotIndex].ActiveWeaponDefId;
            if (activeId >= 0 && _weapons.TryGet(activeId, out definition))
                return true;

            int selected = snapshot.Entities[slotIndex].SelectedWeapon;
            return _weapons.TryGetSlotDefault(selected, out int id) && _weapons.TryGet(id, out definition);
        }

        private bool TryGetFactSource(int slotIndex, out bool isLocal, out WorldSnapshot snapshot)
        {
            isLocal = false;
            snapshot = null;
            if (slotIndex < 0 || slotIndex >= SimConstants.MaxEntities) return false;

            isLocal = IsLocalSlot(slotIndex);
            if (isLocal) return true;

            if (!_snapshots.HasSource)
            {
                if (!_sim.IsAlive(slotIndex)) return false;
                isLocal = true;
                return true;
            }

            return _snapshots.TryGetRenderSnapshot(out snapshot) && AliveIn(snapshot, slotIndex);
        }

        private static bool AliveIn(WorldSnapshot snapshot, int slotIndex)
            => (snapshot.AliveBitmap[slotIndex >> 5] & (1u << (slotIndex & 31))) != 0u;
    }

    /// <summary>Sim 位姿 → 视图 Transform 的落位数学（位置 1:1，Yaw 恒差 90°）。</summary>
    internal static class BattleEntityViewMath
    {
        public static void Place(Transform t, in SimVector3 pos, float yaw)
        {
            t.position = new Vector3(pos.X, pos.Y, pos.Z);
            t.rotation = FacingRotation(yaw);
        }

        public static Quaternion FacingRotation(float yaw)
            => Quaternion.Euler(0f, 90f - yaw * Mathf.Rad2Deg, 0f);
    }
}
