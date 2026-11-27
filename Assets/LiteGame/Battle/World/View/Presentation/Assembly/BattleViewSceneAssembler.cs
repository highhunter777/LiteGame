using LiteGame.Battle.Combat.Weapons.Presentation;
using LiteGame.Battle.Combat.Weapons.Presentation.Fx;
using LiteGame.App.Contracts;
using LiteGame.Battle.World.Camera.Presentation;
using LiteGame.Battle.Combat.Characters.Presentation;
using LiteGame.Battle.Combat.Characters.Presentation.Drivers.Aim;
using LiteGame.Battle.Combat.Feedback.Presentation.DamageNumbers;
using LiteGame.Battle.Combat.Input.Logic;
using LiteGame.Battle.Session.Logic.Contracts;
using LiteGame.Battle.World.View.Presentation.Entities;
using System;
using System.Collections.Generic;
using LiteFramework;
using LiteSim;
using LiteSim.Map;
using LiteSim.Weapon;
using UnityEngine;
using LiteGame;
using LiteSim.Config;


using LiteFramework.Core.Event;
using LiteFramework.Core.Logging;
using LiteFramework.Services.Content.Loading;
using LiteSim.World;




namespace LiteGame.Battle.World.View.Presentation.Assembly
{
    /// <summary>
    /// 对局**视图本体装配器**：BattleEntityView（镜像/插值/静默门/相机服务）→ 移动动画驱动 → 瞄准激光 → 出生保护壳。
    /// </summary>
    internal sealed class BattleViewSceneAssembler
    {
        private Transform _viewRoot;
        private GameObject _prefab;
        private AssetLease<Material> _bodyGlowMaterialLease;

        public BattleEntityView EntityView { get; private set; }
        public CharacterLocomotionDriver Locomotion { get; private set; }
        public BattleLaserDriver Laser { get; private set; }
        public BattleProtectionFxDriver ProtectionFx { get; private set; }

        /// <summary>建视图 + 挂本局数据源 + 移动动画驱动（须在 StartGame 之后调用）。</summary>
        /// <param name="attachView">视图端口挂载口（把建好的视图交给对局上下文接线；本件不认识上下文）。</param>
        public void AttachEntityView(WorldState predictedState, WeaponCatalog weapons, IEventBus events, Action<IBattleView> attachView,
            Transform viewRoot, GameObject prefab, ICameraService camera, float aimMoveSpeed,
            Func<Vector3?> aimPointOf = null,
            WeaponGripCatalog gripCatalog = null,
            WeaponPresentationCatalog weaponPresentation = null,
            IReadOnlyDictionary<int, GameObject> weaponPrefabs = null,
            IReadOnlyDictionary<string, RuntimeAnimatorController> archetypeControllers = null,
            MapData map = null)
        {
            _viewRoot = viewRoot;
            _prefab = prefab;
            EntityView = new BattleEntityView(predictedState, weapons, viewRoot,
                factory: InstantiateView,
                recycler: null,                                   // 自有池（EntityService 接线归表现域批）
                camera: camera,
                events: events);                                  // 帧事件唯一投递面（Match 作用域总线）
            attachView?.Invoke(EntityView);

            Locomotion = new CharacterLocomotionDriver(EntityView, aimMoveSpeed,
                cameraPitchOf: camera != null ? (Func<float>)(() => camera.LookPitch) : null,   // TPS 俯仰姿态源
                aimPointOf: aimPointOf,                           // ADS/腰射枪口对齐源（准心世界点）
                gripCatalog: gripCatalog,                         // grip.bin 装载的持枪数据（null = 降级）
                weaponPresentation: weaponPresentation,
                weaponPrefabs: weaponPrefabs,
                archetypeControllers: archetypeControllers,
                map: map);
        }

        /// <summary>挂瞄准激光（端点判定与显隐归驱动；本方法只装配）。</summary>
        public void AttachLaser(InputService input, GameObject laserBeam, WorldState state, MapData map,
            Func<bool?> laserSightOverride = null, WeaponPresentationCatalog weaponPresentation = null)
        {
            if (laserBeam == null) return;                        // 资产缺失已在取件处降级（警告过）
            var line = laserBeam.GetComponent<UnityEngine.LineRenderer>();
            if (line == null)
            {
                Log.Warning($"激光束 prefab 缺 LineRenderer——瞄准激光降级:{BattleViewAssets.LaserSightPrefab}", GameLogTags.Battle);
                return;
            }
            // 本局显示规则随视图装配注入。
            Laser = new BattleLaserDriver(EntityView, input, state, map, line, laserSightOverride,
                weaponPresentation, ActiveMuzzleOf, _viewRoot);
            Log.Info("laser-attached", GameLogTags.Battle);
        }

        /// <summary>按槽位查询当前激活武器的枪口挂点（供火光与激光同源消费）。</summary>
        public Transform ActiveMuzzleOf(int slot)
            => Locomotion != null && Locomotion.TryGetActiveMuzzle(slot, out Transform muzzle) ? muzzle : null;

        /// <summary>通知槽位武器触发开火程序化微动（后坐弹簧 + 枪栓/护木往复）。</summary>
        public void NotifyWeaponFire(int slot) => Locomotion?.NotifyFire(slot);

        /// <summary>挂出生无敌贴身流光（保护态内按槽位在对应角色视图上点亮 <see cref="BodyGlow"/>）。</summary>
        public void AttachProtectionFx(AssetLease<Material> glowMaterialLease)
        {
            if (glowMaterialLease == null || glowMaterialLease.Asset == null) return;
            _bodyGlowMaterialLease = glowMaterialLease;
            ProtectionFx = new BattleProtectionFxDriver(
                EntityView.IsProtected,
                ViewOf,
                _bodyGlowMaterialLease.Asset);
            Log.Info("protection-fx-attached", GameLogTags.Battle);
        }

        /// <summary>移动动画（视图位置已更新，再解析目标姿态）。</summary>
        public void TickMovement(float elapseSeconds) => Locomotion?.Tick(elapseSeconds);

        /// <summary>世界表现件：保护壳 → 瞄准激光（同帧顺序固定）。</summary>
        public void TickWorldFx()
        {
            ProtectionFx?.Tick();
            Laser?.Tick();
        }

        public void DisposeMovement()
        {
            Locomotion?.Dispose();               // 先停动画驱动（视图消费者），再拆视图本体
            Locomotion = null;
        }

        public void DisposeLaser()
        {
            Laser?.Dispose();                    // 束实例随 _viewRoot 销毁；租约随作用域归还
            Laser = null;
        }

        public void DisposeProtectionFx()
        {
            ProtectionFx?.Dispose();
            ProtectionFx = null;
            _bodyGlowMaterialLease = null;
        }

        /// <summary>视图引用清空（视图根销毁前调用；租约引用归 assets 清）。</summary>
        public void Detach()
        {
            EntityView = null;
            _prefab = null;
            _viewRoot = null;
        }

        /// <summary>本地槽位（未对齐/解析失败 = -1）——死亡 HUD / 保护壳驱动的注入缝。</summary>
        public int LocalSlot()
        {
            if (EntityView == null || EntityView.LocalEntityId == 0L) return -1;
            return EntityView.TryGetSlot(EntityView.LocalEntityId, out int slot) ? slot : -1;
        }

        /// <summary>本地是否阵亡（预测态锁存判据——<see cref="BattleEntityView.IsDead"/> 单源）。</summary>
        public bool IsLocalDead()
        {
            int slot = LocalSlot();
            return slot >= 0 && EntityView.IsDead(slot);
        }

        /// <summary>本地玩家是否处于瞄准态（右键 ADS）——喂相机语义源。</summary>
        public bool IsLocalAiming()
        {
            return EntityView != null && EntityView.LocalEntityId != 0
                && EntityView.TryGetSlot(EntityView.LocalEntityId, out int slot)
                && EntityView.IsAiming(slot);
        }

        public long LocalEntityId => EntityView != null ? EntityView.LocalEntityId : 0L;

        /// <summary>槽位 → 角色视图（保护壳跟随目标；缺 = null）。</summary>
        private GameObject ViewOf(int slot)
            => EntityView != null && EntityView.TryGetView(slot, out GameObject view) ? view : null;

        private GameObject InstantiateView(string location, Transform parent)
        {
            if (_prefab == null) return null;
            var go = UnityEngine.Object.Instantiate(_prefab, parent);
            go.name = location;

            // 复活/传送会把视图瞬移到出生点：预制体部分 SkinnedMeshRenderer 关闭了离屏更新，
            // 死亡姿态留下的包围盒仍停在旧位置，传送后渲染器会被永久剔除（模型消失）。
            var skinned = go.GetComponentsInChildren<SkinnedMeshRenderer>(true);
            for (int i = 0; i < skinned.Length; i++) skinned[i].updateWhenOffscreen = true;
            return go;
        }
    }
}
