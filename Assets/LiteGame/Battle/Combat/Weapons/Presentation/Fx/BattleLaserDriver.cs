using LiteMath;
using LiteGame.Battle.Combat.Input.Logic;
using LiteGame.Battle.Simulation.Prediction.Logic;
using LiteGame.Battle.World.View.Presentation.Entities;
using LiteSim.Combat.Shooting;
using System;
using LiteFramework;
using LiteSim;
using LiteSim.Combat;
using LiteSim.Map;
using UnityEngine;
using UnityEngine.Rendering;
using LiteGame;

using LiteFramework.Core.Event;
using LiteFramework.Services.Presentation;
using LiteFramework.Core.Scope;
using LiteSim.Pipeline;
using LiteSim.World;


namespace LiteGame.Battle.Combat.Weapons.Presentation.Fx
{
    /// <summary>
    /// 武器瞄准激光表现组件：束实例挂到武器挂载点、沿枪管方向出射。
    /// </summary>
    public sealed class BattleLaserDriver : IPresentationComponent
    {
        public PresentationPhase Phase => PresentationPhase.WorldFx;
        public int Order => 5;

        public void Attach(IEventBus events, SubscriptionBag subscriptions) { }
        void IPresentationComponent.Tick(float deltaSeconds) => Tick();
        private readonly BattleEntityView _view;
        private readonly InputService _input;          // 仅被拦门（模态 UI）；null = 无输入形态（不拦）
        private readonly WorldState _state;             // 本地预测态（SelectedWeapon/WeaponDefId——只读）
        private readonly MapData _map;              // 障碍射线用图（两端单源：同份 tbmap 投影——经 BattleContext 注入）
        private readonly Func<bool?> _laserSightOverride;  // 可选激光表现覆写（null = 按武器定义策略）
        private readonly WeaponPresentationCatalog _weaponPresentation;
        private readonly Func<int, Transform> _activeMuzzleOf;
        private readonly Transform _detachedParent;
        private readonly LineRenderer _beam;
        private bool _disposed;

        public BattleLaserDriver(BattleEntityView view, InputService input, RollbackSim sim, MapData map,
            LineRenderer beam, Func<bool?> laserSightOverride = null,
            WeaponPresentationCatalog weaponPresentation = null,
            Func<int, Transform> activeMuzzleOf = null,
            Transform detachedParent = null)
            : this(view, input, sim?.State ?? throw new ArgumentNullException(nameof(sim)), map, beam,
                laserSightOverride, weaponPresentation, activeMuzzleOf, detachedParent)
        {
        }

        internal BattleLaserDriver(BattleEntityView view, InputService input, WorldState state, MapData map,
            LineRenderer beam, Func<bool?> laserSightOverride = null,
            WeaponPresentationCatalog weaponPresentation = null,
            Func<int, Transform> activeMuzzleOf = null,
            Transform detachedParent = null)
        {
            _view = view ?? throw new ArgumentNullException(nameof(view));
            _input = input;
            _state = state ?? throw new ArgumentNullException(nameof(state));
            _map = map ?? throw new ArgumentNullException(nameof(map));
            _beam = beam ?? throw new ArgumentNullException(nameof(beam));
            _laserSightOverride = laserSightOverride;
            _weaponPresentation = weaponPresentation ?? WeaponPresentationCatalog.Default;
            _activeMuzzleOf = activeMuzzleOf;
            _detachedParent = detachedParent != null ? detachedParent : _beam.transform.parent;

            // 实例一次性配置（prefab 是 2 点/宽 0.03 的美术资产，驱动只改驱动面）：
            // 挂载点本地空间 + 不投影——发光束不该在场景里拉出影子（束位姿归挂载点，驱动不写）
            _beam.useWorldSpace = false;
            _beam.shadowCastingMode = ShadowCastingMode.Off;
            _beam.receiveShadows = false;
            _beam.positionCount = 2;
            if (_beam != null) _beam.transform.gameObject.SetActive(false);
        }

        /// <summary>每渲染帧驱动（ProcedureBattle.OnUpdate 末段——视图/准心之后）。</summary>
        public void Tick()
        {
            if (_disposed) return;

            bool localReady = _view.HasLocalDisplay && _view.LocalEntityId != 0;
            bool blocked = _input != null && _input.IsBlocked;
            Vector3 localEnd = Vector3.zero;
            bool show = localReady && !blocked && TryResolveFacts(out localEnd);

            if (!show)
            {
                DetachBeam();
                _beam.transform.gameObject.SetActive(false);
                return;
            }

            _beam.transform.gameObject.SetActive(true);
            _beam.SetPosition(0, Vector3.zero);         // 挂载点本位
            _beam.SetPosition(1, localEnd);              // 挂载点本地空间端点
        }

        /// <summary>解算本帧激光端点（挂载点本地空间）。</summary>
        private bool TryResolveFacts(out Vector3 localEnd)
        {
            localEnd = Vector3.zero;
            if (!_view.TryGetSlot(_view.LocalEntityId, out int slot)) return false;
            if (_view.IsDead(slot)) return false;                    // 尸体不出激光（本地槽读预测态）

            // 武器支持位：未装备 → 藏；def id 走武器表策略（测试模式直通——任何武器都支持）。
            ref EntityState e = ref _state.Entities[slot];
            if (e.SelectedWeapon < 0 || e.SelectedWeapon >= SimConstants.WeaponSlotsPerEntity) return false;
            int defId = _state.Weapons[slot * SimConstants.WeaponSlotsPerEntity + e.SelectedWeapon].WeaponDefId;
            if (!LaserSightPolicy.Supports(defId, _weaponPresentation, _laserSightOverride)) return false;

            // 激光器装在武器上：无挂载点（无武器）→ 无激光——诚实退化。
            Transform mount = ResolveMount(slot);
            if (mount == null) return false;
            AttachBeam(mount);

            // 激光器固定在枪管上：严格沿枪管前向 mount.forward 直射（不折弯）；枪口对齐由 WeaponAimConstraint 负责。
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

        /// <summary>动态解析当前激活武器的 Muzzle（切枪后立即切到新武器枪口）。</summary>
        private Transform ResolveMount(int slot)
        {
            Transform active = _activeMuzzleOf != null ? _activeMuzzleOf(slot) : null;
            if (active != null) return active;
            if (!_view.TryGetView(slot, out var view) || view == null) return null;
            return WeaponMounts.FindMuzzle(view.transform);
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

        /// <summary>切到无激光武器或角色离场时把共享激光束归还到视图根，避免跟随武器失活或被连带销毁。</summary>
        private void DetachBeam()
        {
            if (_beam == null) return;
            if (_beam.transform.parent != _detachedParent)
                _beam.transform.SetParent(_detachedParent, false);
        }

        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true;
            DetachBeam();
            if (_beam != null) _beam.transform.gameObject.SetActive(false);             // 实例销毁归流程（随视图根拆）
        }
    }
}
