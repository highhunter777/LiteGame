using LiteGame.App.Contracts.BattleLifecycle;
using LiteGame.Battle.Combat.Input.Logic;
using LiteSim.Combat.Config;
using LiteSim.Combat.Shooting;
using System;
using LiteFramework;
using LiteSim;
using LiteSim.Combat;
using LiteSim.Input;
using LiteSim.Determinism;
using LiteSim.Map;
using UnityEngine;
using UnityEngine.InputSystem;
using LiteSim.Pipeline;
using LiteSim.World;


namespace LiteGame.Battle.Combat.Input.Presentation
{
    /// <summary>
    /// New Input System 设备源（IIntentSource 的 Input System 实现， 《角色状态与动作专项设计》§3 第 1 件"键鼠和触屏输出相同的 Move/Aim/Buttons"）。
    /// </summary>
    public sealed class NewInputIntentSource : IIntentSource, IAimWorldSink, IAimMapSink, IAimCameraSink, ILookDevice, ITrainingPanelHotkeyDevice, ILoadoutPanelHotkeyDevice, IDisposable
    {
        // 未命中实体与障碍时，按当前地图 GroundY 平面求射程内交点兜底。
        private Plane _groundPlane = new Plane(Vector3.up, Vector3.zero);

        private readonly PlayerInputActions _actions;
        private readonly bool _ownsActions;      // 自建资产时负责释放；外部传入（装配根共享）由调用方释放
        private readonly IBattleLookPreferences _lookPreferences;
        private UnityEngine.Camera _camera;
        private bool _aimToggled;
        private bool _prevAimPressed;

        // 屏心射线解算出的世界点。角色朝向和弹道都从这个点派生。
        private float _aimPointX;
        private float _aimPointY;
        private float _aimPointZ;
        private bool _disposed;

        // 预测世界、地图与本地槽位（缺失时跳过对应求交）。
        private WorldState _aimWorld;
        private MapData _aimMap;
        private bool _hasAimMap;
        private int _localSlot = -1;

        private Vector3 _aimPointWorld; // 本帧解算的**目标点**（三维；无解算帧 = false）
        private bool _hasAimPoint;

        // 自由观察冻结（Alt；由 BattleLookController 控制）：冻结期写缓存点/缓存移动基准 yaw。
        private bool _aimFrozen;
        private float _frozenAimX;
        private float _frozenAimY;
        private float _frozenAimZ;
        private float _frozenBasisYawRad;

        // 接近垂直时，移动沿用上次有效朝向。
        private float _lastBasisYawRad;

        // 相机前向水平投影长度的平方下限。
        private const float PlanarYawMinSqr = 0.008f;
        /// <summary>
        /// 最近一次采样解算出的**瞄准目标点**（世界坐标）。
        /// </summary>
        public bool TryGetAimPoint ( out Vector3 point ) { point = _aimPointWorld; return _hasAimPoint; }
        public string Name => "new-input-system";
        public bool TrainingPanelTogglePressed => !_disposed && _actions.GamePlay.ToggleTrainingPanel.WasPressedThisFrame();
        public bool LoadoutPanelTogglePressed => !_disposed && _actions.GamePlay.ToggleLoadoutPanel.WasPressedThisFrame();
        public float ScopeZoomScrollDelta => !_disposed ? _actions.GamePlay.ScopeZoom.ReadValue<Vector2>().y : 0f;

        /// <param name="actions">Action 资产包装（装配根创建并持有；null = 自建，由本类释放）。</param>
        /// <param name="camera">瞄准解算相机（null 时尝试取当前主相机）。</param>
        public NewInputIntentSource(PlayerInputActions actions = null, UnityEngine.Camera camera = null,
            IBattleLookPreferences lookPreferences = null)
        {
            _ownsActions = actions == null;
            _actions = actions ?? new PlayerInputActions();
            _camera = camera;
            _lookPreferences = lookPreferences;
            _actions.GamePlay.Enable();          // 采集前置：动作图未启用时读数恒为零（静默失效的经典形态）
        }

        public void ResetAimToggle()
        {
            _aimToggled = false;
            _prevAimPressed = false;
        }

        /// <summary>
        /// 瞄准解算相机（装配根注入：表现域建好主相机后设一次）。
        /// </summary>
        public void SetAimCamera(UnityEngine.Camera camera) => _camera = camera;

        /// <summary>
        /// 注入本地预测世界与本地玩家槽位（IAimWorldSink）。
        /// </summary>
        public void SetAimWorld(WorldState world, int localSlot)
        {
            _aimWorld = world;
            _localSlot = world != null ? localSlot : -1;
        }

        public void SetAimMap(MapData map)
        {
            _aimMap = map;
            _hasAimMap = true;
            float groundY = map != null ? map.GroundY : 0f;
            _groundPlane = new Plane(Vector3.up, new Vector3(0f, groundY, 0f));
        }

        public void ClearAimMap()
        {
            _aimMap = default;
            _hasAimMap = false;
            _groundPlane = new Plane(Vector3.up, Vector3.zero);
        }

        /// <summary>预测世界与本地槽位是否可供实体求交。</summary>
        private bool HasAimWorld()
            => _aimWorld != null && _localSlot >= 0 && _localSlot < SimConstants.MaxEntities;

        /// <summary>
        /// 相机射线 → 瞄准目标点：统一对实体圆柱、地图障碍与地面求最近交点（单源 SimRaycast），
        /// 并排除落在射手身后的近相机遮挡点，确保准心、瞄准线与弹道落点一致。
        /// </summary>
        private Vector3 ResolveAimPoint(Ray ray, in SimVector3 shooterPos)
        {
            float range = _aimWorld != null ? _aimWorld.Values.HitscanRange : CombatConfigPort.HitscanRange;
            var rayOrigin = new SimVector3(ray.origin.x, ray.origin.y, ray.origin.z);
            var rayDir = new SimVector3(ray.direction.x, ray.direction.y, ray.direction.z);
            Vector3 shooterVec = new Vector3(shooterPos.X, shooterPos.Y, shooterPos.Z);
            // 相机通常在角色后方数米，求交上限要覆盖相机到角色的距离 + 武器射程
            float camToShooter = Vector3.Distance(ray.origin, shooterVec);
            float maxRayDist = range + camToShooter;

            bool hasHit = false;
            float bestT = maxRayDist;

            if (HasAimWorld()
                && SimRaycast.RaycastEntities(_aimWorld, _localSlot, in rayOrigin, in rayDir,
                    maxRayDist, out _, out float entityT, _aimWorld.Values.Geometry))
            {
                Vector3 candidate = ray.GetPoint(entityT);
                if (Vector3.Dot(candidate - shooterVec, ray.direction) > 0f
                    && SquaredDistanceToShooter(candidate, in shooterPos) <= range * range)
                {
                    hasHit = true;
                    bestT = entityT;
                }
            }

            if (_hasAimMap
                && SimRaycast.RaycastObstacles(in _aimMap, in rayOrigin, in rayDir, bestT, out float obsT))
            {
                Vector3 candidate = ray.GetPoint(obsT);
                if (Vector3.Dot(candidate - shooterVec, ray.direction) > 0f
                    && SquaredDistanceToShooter(candidate, in shooterPos) <= range * range
                    && (!hasHit || obsT < bestT))
                {
                    hasHit = true;
                    bestT = obsT;
                }
            }

            if (hasHit) return ray.GetPoint(bestT);

            // 地面兜底：超程与瞄天同走射程截断。
            if (_groundPlane.Raycast(ray, out float distance))
            {
                Vector3 ground = ray.GetPoint(distance);
                if (Vector3.Dot(ground - shooterVec, ray.direction) > 0f
                    && SquaredDistanceToShooter(ground, in shooterPos) <= range * range)
                {
                    return ground;
                }
            }

            return RangeClampedPoint(ray, in shooterPos, range);
        }

        private static float SquaredDistanceToShooter(Vector3 p, in SimVector3 shooterPos)
        {
            float dx = p.x - shooterPos.X;
            float dy = p.y - shooterPos.Y;
            float dz = p.z - shooterPos.Z;
            return dx * dx + dy * dy + dz * dz;
        }

        /// <summary>沿相机射线取"距射手恰为射程"的截断点（射线与以射手为心、射程为半径的球面交的远根）。
        /// 射线起点近肩必在球内 ⇒ 恒有正根；数学退化（判别式非正/负根）回射线起点，由调用方口径兜底。</summary>
        private static Vector3 RangeClampedPoint(Ray ray, in SimVector3 shooterPos, float range)
        {
            Vector3 oc = ray.origin - new Vector3(shooterPos.X, shooterPos.Y, shooterPos.Z);
            float b = 2f * Vector3.Dot(oc, ray.direction);
            float c = Vector3.Dot(oc, oc) - range * range;
            float discriminant = b * b - 4f * c;
            if (discriminant <= 0f) return ray.origin;
            float t = (-b + Mathf.Sqrt(discriminant)) * 0.5f;
            return t > 0f ? ray.origin + ray.direction * t : ray.origin;
        }

        /// <summary>取当前可用的瞄准相机：缓存的失效（随场景销毁）就回落到 <c>Camera.main</c>。</summary>
        private UnityEngine.Camera ResolveCamera()
        {
            if (_camera != null && !ReferenceEquals(_camera, null)) return _camera;

            _camera = UnityEngine.Camera.main;                   // 场景切换后的新主相机（无则 null，见调用点的判定）
            return _camera;
        }

        /// <summary>
        /// 本帧视角增量（像素）。
        /// </summary>
        public Vector2 LookDelta => _actions.GamePlay.Look.ReadValue<Vector2>();

        /// <summary>自由观察按住（新 Input System 的 FreeLook action，Alt）。</summary>
        public bool FreeLookHeld => _actions.GamePlay.FreeLook.IsPressed();

        /// <summary>冻结/解冻瞄准点：冻结时缓存当前 AimPoint 与相机平面 yaw（WASD 基准）。</summary>
        public void SetAimFrozen(bool frozen)
        {
            if (frozen)
            {
                if (!_aimFrozen)
                {
                    _frozenAimX = _aimPointX;
                    _frozenAimY = _aimPointY;
                    _frozenAimZ = _aimPointZ;
                    _frozenBasisYawRad = _camera != null
                        ? _camera.transform.eulerAngles.y * Mathf.Deg2Rad
                        : 0f;
                }
                _aimFrozen = true;
            }
            else
            {
                _aimFrozen = false;
            }
        }

        public IntentSample Sample(in SimVector3 localPos)
        {
            _hasAimPoint = false;
            if (_disposed) return IntentSample.None;
            
            // 未启用/无设备时 InputAction 读数为零——这是"采样到空意图"，不是"没有采样"。
            // 两者的区分见 IntentSample 的注释；本实现只要资产已启用就始终算采到。
            UnityEngine.Camera aimCamera = ResolveCamera();       // 相机同时是瞄准解算源与移动的"屏幕基准"（见下）
            Vector2 move = _actions.GamePlay.Move.ReadValue<Vector2>();
            var frame = default(SimInputFrame);
            float moveX = move.x;
            float moveZ = move.y;                     // 2D 向量的 y 轴先按屏幕"上"理解，再旋进世界（见下）

            bool reloadPressed = _actions.GamePlay.Reload.WasPressedThisFrame();
            int switchSlot = -1;
            if (_actions.GamePlay.SwitchWeapon1.WasPressedThisFrame()) switchSlot = 0;
            else if (_actions.GamePlay.SwitchWeapon2.WasPressedThisFrame()) switchSlot = 1;
            else if (_actions.GamePlay.SwitchWeapon3.WasPressedThisFrame()) switchSlot = 2;
            bool aimActive = ResolveAimActive(reloadPressed || switchSlot >= 0);

            // 自由观察冻结：开火/ADS 当帧自动解除冻结（按相机准心走），其余时间保持冻结点。
            bool fireOrAim = _actions.GamePlay.Fire.IsPressed() || aimActive;
            bool useFrozen = _aimFrozen && !fireOrAim;

            bool planarUsable = true;
            if (aimCamera != null)
            {
                Vector3 camFwd = aimCamera.transform.forward;
                planarUsable = camFwd.x * camFwd.x + camFwd.z * camFwd.z > PlanarYawMinSqr;
            }

            if (aimCamera != null)
            {
                // **相机相对移动**：W = 屏幕上 = 相机平面 forward 投影，D = 屏幕右 = 相机 right—— 肩后/自由相机一旦有 yaw，世界轴直映射的 WASD 会横着走。
                float yawRad;
                if (useFrozen)
                {
                    yawRad = _frozenBasisYawRad;
                }
                else if (planarUsable)
                {
                    yawRad = aimCamera.transform.eulerAngles.y * Mathf.Deg2Rad;
                    _lastBasisYawRad = yawRad;
                }
                else
                {
                    yawRad = _lastBasisYawRad;
                }
                float sin = Mathf.Sin(yawRad);
                float cos = Mathf.Cos(yawRad);
                float wx = moveX * cos + moveZ * sin;  // 屏幕右×(cos,-sin) + 屏幕上×(sin,cos)
                float wz = -moveX * sin + moveZ * cos;
                moveX = wx;
                moveZ = wz;
            }
            frame.MoveX = moveX;
            frame.MoveZ = moveZ;

            // 长度 ≤1 契约：数字键盘/手柄可能有轴向过冲与斜向超长，采集侧负责归一。
            float moveMag2 = frame.MoveX * frame.MoveX + frame.MoveZ * frame.MoveZ;
            if (moveMag2 > 1f)
            {
                float inv = 1f / Mathf.Sqrt(moveMag2);
                frame.MoveX *= inv;
                frame.MoveZ *= inv;
            }
            // 归一化的浮点舍入可能把长度平方推过 1（1+1ulp）——服务器闸门按 >1 整帧拒收
            // （机理与实测值见 IntentVectorLimit 类注释）；出界即按余量收缩，界内逐位不动。
            IntentVectorLimit.EnsureWithinLengthLimit(ref frame.MoveX, ref frame.MoveZ);

            // 瞄准（**AimPoint 单口径**）： **相机屏心射线** → **与预测世界求交得瞄准目标点 P**（实体圆柱未中落地面/截断） → 只上报 P（点即唯一瞄准表示）。
            if (useFrozen)
            {
                _aimPointX = _frozenAimX;
                _aimPointY = _frozenAimY;
                _aimPointZ = _frozenAimZ;
                _aimPointWorld = new Vector3(_frozenAimX, _frozenAimY, _frozenAimZ);
                _hasAimPoint = _frozenAimX != 0f || _frozenAimY != 0f || _frozenAimZ != 0f;
            }
            else if (aimCamera != null)
            {
                // TPS 屏心射线（viewport 中心——分辨率无关）：指针锁定形态下鼠标只驱动相机视角， 瞄准点恒自相机中心解算——不再依赖鼠标屏幕位（Mouse.current 缺席也可解算）。
                var ray = aimCamera.ViewportPointToRay(new Vector3(0.5f, 0.5f, 0f));
                Vector3 point = ResolveAimPoint(ray, in localPos);
                _aimPointWorld = point;
                _hasAimPoint = true;
                _aimPointX = point.x;
                _aimPointY = point.y;
                _aimPointZ = point.z;
            }

            frame.AimPointX = _aimPointX;
            frame.AimPointY = _aimPointY;
            frame.AimPointZ = _aimPointZ;
            frame.Buttons = _actions.GamePlay.Fire.IsPressed() ? SimInputFrame.ButtonFire : 0u;
            frame.Buttons |= aimActive ? SimInputFrame.ButtonAim : 0u;
            frame.Buttons |= _actions.GamePlay.Jump.IsPressed() ? SimInputFrame.ButtonJump : 0u;
            // 换弹 = **按下沿**（离散意图——"按键沿所在的一个逻辑帧"由 InputService 帧边界门收敛；
            // ActionSeq 由 InputService 在帧边界产生，设备源不产 seq）。
            frame.Buttons |= reloadPressed ? SimInputFrame.ButtonReload : 0u;

            // 切枪 = 数字键 1/2 按下沿（槽位 0=主武器/步枪，槽位 1=副武器/霰弹枪）。
            if (switchSlot >= 0)
            {
                frame.Buttons |= SimInputFrame.ButtonSwitchWeapon;
                frame.SelectedWeaponSlot = (byte)switchSlot;
            }
            return new IntentSample(frame);
        }

        private bool ResolveAimActive(bool interrupted)
        {
            bool pressed = _actions.GamePlay.Aim.IsPressed();
            if (_lookPreferences != null && _lookPreferences.ToggleAds)
            {
                if (pressed && !_prevAimPressed) _aimToggled = !_aimToggled;
                _prevAimPressed = pressed;
                if (interrupted) _aimToggled = false;
                return _aimToggled;
            }

            _aimToggled = false;
            _prevAimPressed = pressed;
            return pressed;
        }

        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true;
            if (_actions != null)
            {
                _actions.GamePlay.Disable();     // 采集后置：不 Disable 会触发资产析构断言（生成的 ~PlayerInputActions）
                if (_ownsActions) _actions.Dispose();
            }
        }
    }
}
