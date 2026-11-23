using LiteGame.Battle.World.View.Presentation.Reconcile;
using System;
using LiteSim;
using LiteSim.Weapons;
using LiteSim.Determinism;
using LiteSim.Actions;
using LiteSim.Simulation;
using LiteSim.World;
using LiteCodec.Snapshot;
using UnityEngine;

namespace LiteGame.Battle.World.View.Presentation.Entities
{
    /// <summary>
    /// 表现层事实读口：本地取预测态、远端取渲染帧快照；槽位越界/首快照未到/槽位不在场一律 false。
    /// 只读 Sim，不写任何判定状态。
    /// </summary>
    internal sealed class BattleEntityViewFacts
    {
        private readonly SimWorldState _sim;
        private readonly SnapshotInterpolationBuffer _snapshots;
        private readonly WeaponTable _weapons;
        private readonly Func<long> _localEntityId;
        private readonly Func<float> _snapDistance;

        public BattleEntityViewFacts(SimWorldState sim, SnapshotInterpolationBuffer snapshots, WeaponTable weapons,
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
            if (!TryGetFactSource(slotIndex, out bool isLocal, out SimWorldStateSnapshot snapshot)) return false;
            return isLocal
                ? (_sim.Entities[slotIndex].Flags & EntityFlags.Aiming) != 0u
                : (snapshot.Entities[slotIndex].Flags & EntityFlags.Aiming) != 0u;
        }

        public bool IsFireStance(int slotIndex)
        {
            if (!TryGetFactSource(slotIndex, out bool isLocal, out SimWorldStateSnapshot snapshot)) return false;
            return isLocal
                ? _sim.Entities[slotIndex].FireStanceFrames > 0
                : snapshot.Entities[slotIndex].FireStanceFrames > 0;
        }

        public bool IsDead(int slotIndex)
        {
            if (!TryGetFactSource(slotIndex, out bool isLocal, out SimWorldStateSnapshot snapshot)) return false;
            return isLocal
                ? _sim.Entities[slotIndex].Hp <= 0
                : snapshot.Entities[slotIndex].Hp <= 0;
        }

        public bool IsProtected(int slotIndex)
        {
            if (!TryGetFactSource(slotIndex, out bool isLocal, out SimWorldStateSnapshot snapshot)) return false;
            return isLocal
                ? _sim.Frame < _sim.Entities[slotIndex].InvulnerableUntilFrame
                : snapshot.Frame < snapshot.Entities[slotIndex].InvulnerableUntilFrame;
        }

        public bool TryGetLifeStartFrame(int slotIndex, out int lifeStartFrame)
        {
            lifeStartFrame = 0;
            if (!TryGetFactSource(slotIndex, out bool isLocal, out SimWorldStateSnapshot snapshot)) return false;
            lifeStartFrame = isLocal
                ? _sim.Entities[slotIndex].LifeStartFrame
                : snapshot.Entities[slotIndex].LifeStartFrame;
            return true;
        }

        public bool TryGetRenderPosition(int slotIndex, out SimVector3 position)
            => _snapshots.TryGetRenderPosition(_sim, slotIndex, _snapDistance(), out position);

        public bool IsReloading(int slotIndex)
        {
            if (!TryGetFactSource(slotIndex, out bool isLocal, out SimWorldStateSnapshot snapshot)) return false;

            if (isLocal)
            {
                int sel = _sim.Entities[slotIndex].SelectedWeapon;
                if (sel < 0 || sel >= SimConfig.WeaponSlotsPerEntity) return false;
                return _sim.Weapons[slotIndex * SimConfig.WeaponSlotsPerEntity + sel].State
                    == WeaponSlotState.Reloading;   // lint-allow R3（枚举判等，非浮点精度比较）
            }

            return snapshot.Entities[slotIndex].ActionId == ActionIds.Reload;   // lint-allow R3（整型判等）
        }

        public bool TryGetSpreadDegrees(int slotIndex, out float degrees)
        {
            degrees = 0f;
            if (slotIndex < 0 || slotIndex >= SimConfig.MaxEntities) return false;
            if (!WeaponSystem.IsEquipped(_sim, slotIndex, _weapons, out WeaponDef def, out int _))
                return false;
            degrees = def.Spread;
            return true;
        }

        public bool TryGetReloadSeconds(int slotIndex, out float seconds)
        {
            seconds = 0f;
            if (!TryGetFactSource(slotIndex, out bool local, out SimWorldStateSnapshot snapshot)) return false;
            WeaponDef definition;
            if (local)
            {
                if (!WeaponSystem.IsEquipped(_sim, slotIndex, _weapons, out definition, out int _)) return false;
            }
            else
            {
                int selected = snapshot.Entities[slotIndex].SelectedWeapon;
                if (!_weapons.TryGetSlotDefault(selected, out int id) || !_weapons.TryGet(id, out definition))
                    return false;
            }
            seconds = (float)definition.ReloadFrames / SimConfig.TickRate;
            return seconds > 0f;
        }

        public bool TryGetWeaponDefId(int slotIndex, out int weaponDefId)
        {
            weaponDefId = -1;
            if (slotIndex < 0 || slotIndex >= SimConfig.MaxEntities) return false;
            if (!WeaponSystem.IsEquipped(_sim, slotIndex, _weapons, out WeaponDef def, out int _))
                return false;
            weaponDefId = def.Id;
            return true;
        }

        private bool TryGetFactSource(int slotIndex, out bool isLocal, out SimWorldStateSnapshot snapshot)
        {
            isLocal = false;
            snapshot = null;
            if (slotIndex < 0 || slotIndex >= SimConfig.MaxEntities) return false;

            isLocal = IsLocalSlot(slotIndex);
            if (isLocal) return true;

            return _snapshots.TryGetRenderSnapshot(out snapshot) && AliveIn(snapshot, slotIndex);
        }

        private static bool AliveIn(SimWorldStateSnapshot snapshot, int slotIndex)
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
