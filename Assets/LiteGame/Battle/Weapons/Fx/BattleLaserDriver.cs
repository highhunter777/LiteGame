using LiteGame.Battle.View.Entities;
using LiteSim.Combat.Shooting;
using System;
using LiteFramework;
using LiteSim;
using LiteSim.Combat;
using LiteSim.Map;
using LiteSim.Determinism;
using UnityEngine;
using UnityEngine.Rendering;
using LiteGame;
using LiteGame.Battle.Input;

using LiteGame.Battle.Weapons;
using LiteSim.Simulation;
using LiteSim.World;
using LiteSync.Client.Prediction;


namespace LiteGame.Battle.Weapons.Fx
{
    /// <summary>
    /// 武器瞄准激光驱动（**激光器装在武器上**：束实例挂到武器挂载点、沿枪管方向出射， 端点只由枪口前向决定——不追鼠标，也不收敛到准心/AimPoint）。
    /// </summary>
    public sealed class BattleLaserDriver : IDisposable
    {
        private readonly BattleEntityView _view;
        private readonly InputService _input;          // 仅被拦门（模态 UI）；null = 无输入形态（不拦）
        private readonly SimWorldState _state;             // 本地预测态（SelectedWeapon/WeaponDefId——只读）
        private readonly SimMapData _map;              // 障碍射线用图（两端单源：同份 tbmap 投影——经 BattleContext 注入）
        private readonly global::LiteGame.App.Development.IDevSession _dev;  // 开发会话端口（激光开关；null = 发布/测试装配 = 恒按支持位）
        private readonly LineRenderer _beam;
        private bool _disposed;

        private GameObject _mountView;                 // 挂载点缓存键：所属视图实例（视图重建 → 重解析重挂）
        private Transform _mount;                     // 武器激光挂载点（Weapon_Rifle/Muzzle）

        public BattleLaserDriver(BattleEntityView view, InputService input, RollbackSim sim, SimMapData map,
            LineRenderer beam, global::LiteGame.App.Development.IDevSession dev = null)
            : this(view, input, sim?.State ?? throw new ArgumentNullException(nameof(sim)), map, beam, dev)
        {
        }

        internal BattleLaserDriver(BattleEntityView view, InputService input, SimWorldState state, SimMapData map,
            LineRenderer beam, global::LiteGame.App.Development.IDevSession dev = null)
        {
            _view = view ?? throw new ArgumentNullException(nameof(view));
            _input = input;
            _state = state ?? throw new ArgumentNullException(nameof(state));
            _map = map ?? throw new ArgumentNullException(nameof(map));
            _beam = beam ?? throw new ArgumentNullException(nameof(beam));
            _dev = dev;

            // 实例一次性配置（prefab 是 2 点/宽 0.03 的美术资产，驱动只改驱动面）：
            // 挂载点本地空间 + 不投影——发光束不该在场景里拉出影子（束位姿归挂载点，驱动不写）
            _beam.useWorldSpace = false;
            _beam.shadowCastingMode = ShadowCastingMode.Off;
            _beam.receiveShadows = false;
            _beam.positionCount = 2;
            _beam.transform.gameObject.SetActive(false);
        }

        /// <summary>每渲染帧驱动（ProcedureBattle.OnUpdate 末段——视图/准心之后）。</summary>
        public void Tick()
        {
            if (_disposed) return;

            bool localReady = _view.HasLocalDisplay && _view.LocalEntityId != 0;
            bool blocked = _input != null && _input.IsBlocked;
            Vector3 localEnd = Vector3.zero;
            bool show = localReady && !blocked && TryResolveFacts(out localEnd);

            _beam.transform.gameObject.SetActive(show);
            if (!show) return;

            _beam.SetPosition(0, Vector3.zero);         // 挂载点本位
            _beam.SetPosition(1, localEnd);              // 挂载点本地空间端点
        }

/// <summary>
/// 解算本帧激光端点（挂载点本地空间）。
/// </summary>
        private bool TryResolveFacts(out Vector3 localEnd)
        {
            localEnd = Vector3.zero;
            if (!_view.TryGetSlot(_view.LocalEntityId, out int slot)) return false;
            if (_view.IsDead(slot)) return false;                    // 尸体不出激光（本地槽读预测态）

            // 武器支持位：未装备 → 藏；def id 走策略（测试模式直通——任何武器都支持）。
            ref EntitySlot e = ref _state.Entities[slot];
            if (e.SelectedWeapon < 0 || e.SelectedWeapon >= SimConfig.WeaponSlotsPerEntity) return false;
            int defId = _state.Weapons[slot * SimConfig.WeaponSlotsPerEntity + e.SelectedWeapon].WeaponDefId;
            if (!LaserSightPolicy.Supports(defId, _dev)) return false;

            // 激光器装在武器上：无挂载点（灰盒无武器）→ 无激光——诚实退化，不拿 Sim 原点造第二视觉源。
            Transform mount = ResolveMount(slot);
            if (mount == null) return false;
            AttachBeam(mount);

            // 枪管射线：方向 = 挂载点世界前向（含俯仰），起点 = 挂载点世界位；端点写回挂载点本地空间。
            // 不读 AimPoint/准心，也不因瞄准/开火窗改变方向（用户裁决：激光落点不用跟准心）。
            Vector3 forward = mount.forward;
            Vector3 origin = mount.position;
            float t = TraceBeam(new SimVector3(origin.x, origin.y, origin.z),
                new SimVector3(forward.x, forward.y, forward.z), slot);
            Vector3 endWorld = origin + forward * t;
            localEnd = mount.InverseTransformPoint(endWorld);
            return true;
        }

        private float TraceBeam(in SimVector3 origin, in SimVector3 direction, int skipSlot)
        {
            float range = _state.Values.HitscanRange;
            SimRaycast.RaycastEntities(_state, skipSlot, in origin, in direction, range,
                out _, out float t, _state.Values.Geometry);
            return SimRaycast.RaycastObstacles(_map, in origin, in direction, t, out float obstacleT)
                ? obstacleT : t;
        }

        /// <summary>武器激光挂载点（按视图实例缓存——视图回收/重建后重解析）。</summary>
        private Transform ResolveMount(int slot)
        {
            if (!_view.TryGetView(slot, out var view)) return null;
            if (_mount != null && _mountView == view) return _mount;

            _mountView = view;
            _mount = WeaponMounts.FindMuzzle(view.transform);   // 挂点解析单源（枪口火光同用）
            return _mount;
        }

        /// <summary>束挂到挂载点（挂载点换代时重挂；本地位/转/缩放归零——束几何完全由本地空间点表达）。</summary>
        private void AttachBeam(Transform mount)
        {
            if (_beam.transform.parent == mount) return;             // 已挂当前挂载点（幂等）

            _beam.transform.SetParent(mount, false);
            _beam.transform.localPosition = Vector3.zero;
            _beam.transform.localRotation = Quaternion.identity;
            _beam.transform.localScale = Vector3.one;
        }

        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true;
            _beam.transform.gameObject.SetActive(false);             // 实例销毁归流程（随视图根拆）
        }
    }
}
