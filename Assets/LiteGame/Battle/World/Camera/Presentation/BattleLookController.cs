using LiteGame.Battle.Combat.Input.Logic;
using LiteGame.Battle.Combat.Input.Presentation;
using LiteGame.Battle.Combat.Weapons.Presentation;
using LiteGame.Battle.Hud.Presentation.Crosshair;
using LiteGame.Battle.World.View.Presentation.Entities;
using System;
using System.Collections.Generic;
using System.Runtime.ExceptionServices;
using LiteFramework;
using LiteSim;
using LiteSim.Input;
using UnityEngine;
using LiteGame;
using LiteGame.App.Contracts.BattleLifecycle;
using LiteFramework.Services.Input;

namespace LiteGame.Battle.World.Camera.Presentation
{
    /// <summary>
    /// 对局**视角/指针输入控制器**：鼠标增量 → 相机 yaw/pitch（含 ADS 灵敏度收敛与 GM 调参覆写）、 相机瞄准混合门（含复活复位）、瞄准点注入。
    /// </summary>
    internal sealed class BattleLookController
    {
        /// <summary>松开 Alt 后相机回正的时长（秒；用户裁决 0.15s）。</summary>
        internal const float FreeLookRecenterSeconds = 0.15f;

        /// <summary>回正指数锐度（1/s）；0.15s 内基本收敛。</summary>
        private const float FreeLookRecenterSharpness = 24f;

        private readonly InputService _input;
        private readonly ICameraService _camera;
        private readonly IBattleLookPreferences _lookPreferences;   // 玩家偏好（倍率/反转；null = 纯机制常量，测试装配）
        private readonly PointerLockService _pointer = new PointerLockService();   // Cursor 的唯一写者
        private readonly CameraAimBlendDriver _aimBlend;   // 瞄准事实 → 相机混合（宽度取相机域常量单源）

        private bool _disposed;
        private BattleEntityView _view;
        private WeaponPresentationCatalog _weaponPresentation;
        private ILookDevice _lookDevice;              // 自由视角设备能力（增量/肩位/自由观察冻结；null = 无形态）
        private Func<Vector2> _lookDeltaOf;           // 视角增量来源（设备源适配器 LookDelta；随本局设备源挂/摘）
        private Func<Vector3?> _aimPointOf;           // 瞄准点来源（世界坐标；null = 无设备形态）
        private int _lastRespawnSerial;               // 本地复活序号（瞄准门一次性复位用）

        // M107 狙击开镜（4x / 8x 滚轮双倍率）：隐藏本地角色模型、切低 FOV、压低灵敏度并叠出 2D 狙击镜遮罩。
        private const float Scope4xFov = 15f;
        private const float Scope8xFov = 7.5f;
        private const float Scope4xSensScale = 0.35f;
        private const float Scope8xSensScale = 0.18f;
        private BattleScopeOverlayDriver _scopeOverlay;
        private bool _scoped;
        private bool _scopeZoom8x;
        private readonly List<Renderer> _hiddenLocalRenderers = new List<Renderer>(16);

        // 自由观察（Alt）：进入时保存相机角，松开后回正；开火/ADS 立即退出并保持当前视角。
        private bool _freeLooking;
        private bool _aimFrozen;
        private float _savedLookYaw;
        private float _savedLookPitch;
        private float _recenterRemaining;

        public BattleLookController(InputService input, ICameraService camera, IBattleLookPreferences lookPreferences = null)
        {
            _input = input;
            _camera = camera;
            _lookPreferences = lookPreferences;
            _aimBlend = new CameraAimBlendDriver(camera, CameraBlendDefaults.AimBlendSeconds);
        }

        /// <summary>本帧瞄准点（世界坐标；无设备形态/无点 = null）——传送命令等外部消费者读口。</summary>
        public Vector3? AimPoint => _aimPointOf?.Invoke();

        /// <summary>当前是否处于狙击镜开镜状态（供普通准心隐藏）。</summary>
        public bool IsScoped => _scoped;

        /// <summary>挂本局视图与设备源适配器（设备源已在装配根装好；本件只取增量/瞄准点读口）。</summary>
        public void Attach(BattleEntityView view, WeaponPresentationCatalog weaponPresentation = null,
            BattleScopeOverlayDriver scopeOverlay = null)
        {
            if (_disposed) throw new ObjectDisposedException(nameof(BattleLookController));
            _view = view;
            _weaponPresentation = weaponPresentation ?? WeaponPresentationCatalog.Default;
            _scopeOverlay = scopeOverlay;
            _lookDevice = _input?.Source as ILookDevice;
            _lookDeltaOf = LookDeltaOf(_input);
            _aimPointOf = AimPointOf(_input);
        }

        /// <summary>每渲染帧：复活复位 → 计算控制态 → 视角增量 → 瞄准态/瞄准点 → 指针锁定（顺序固定）。</summary>
        public void Tick(float elapseSeconds)
        {
            if (_disposed) return;
            // 复活复位：上一条命的 ADS 门控态不得跨命沿用（否则复活瞬间镜头被钉在瞄准机上）。
            if (_view != null && _view.LocalRespawnSerial != _lastRespawnSerial)
            {
                _lastRespawnSerial = _view.LocalRespawnSerial;
                ExitFreeLookImmediate();          // 复活不沿用上一条命的自由观察冻结
                _lookDevice?.ResetAimToggle();
                _aimBlend.Reset();
            }
            // 对局控制中（视图建好、本地在场、未被上下文门拦、存活）才吃视角增量：
            // 模态 UI/死亡/加载段鼠标不应在背后带动相机（PUBG 的解锁形态同口径）。
            bool pointerLocked = _view != null && _view.HasLocalDisplay && _view.LocalEntityId != 0
                && (_input == null || !_input.IsBlocked) && !IsLocalDead();
            if (!pointerLocked) _lookDevice?.ResetAimToggle();

            bool aiming = IsLocalAiming();
            UpdateSniperScope(pointerLocked, aiming);
            bool fireHeld = (_input != null)
                && (_input.Pending.Buttons & SimInputFrame.ButtonFire) != 0u;
            bool freeLookHeld = pointerLocked && _camera != null && _lookDevice != null
                && _lookDevice.FreeLookHeld && !aiming && !fireHeld;

            // 自由观察开始：保存相机角，冻结 AimPoint/移动基准；鼠标继续转相机。
            if (freeLookHeld && !_freeLooking)
            {
                _freeLooking = true;
                _recenterRemaining = 0f;
                _savedLookYaw = _camera.LookYaw;
                _savedLookPitch = _camera.LookPitch;
                FreezeAim(true);
            }
            else if (_freeLooking && !freeLookHeld)
            {
                _freeLooking = false;
                // 开火/ADS/死亡/解锁：立即退出并保持当前相机视角；普通松 Alt 才回正。
                if (aiming || fireHeld || !pointerLocked) ExitFreeLookImmediate();
                else _recenterRemaining = FreeLookRecenterSeconds;
            }

            // 视角增量（第三人称自由视角）：鼠标 delta → 相机 yaw/pitch（纯视图侧，不上行）。
            Vector2 look = pointerLocked && _lookDeltaOf != null ? _lookDeltaOf() : Vector2.zero;
            bool mouseMoved = look != Vector2.zero;
            if (mouseMoved)
            {
                // 手动推鼠标 = 默认自由视角接管：取消回正并解冻 AimPoint。
                if (_recenterRemaining > 0f) ExitFreeLookImmediate();

                // 灵敏度 = 机制常量 × 玩家倍率；ADS 再乘机制收敛比 × 玩家 ADS 倍率。
                // 优先级：GM 覆写（开发三宏）> 产品倍率 > 机制常量。
                float scopeScale = _scoped ? (_scopeZoom8x ? Scope8xSensScale : Scope4xSensScale) : 1f;
                float sensitivity = LookTuning.SensitivityOf(LookTuning.LookSensitivityRadPerPixel)
                    * SensitivityMultiplier()
                    * (aiming
                        ? LookTuning.AdsScaleOf(LookTuning.AdsLookSensitivityScale) * AdsMultiplier()
                        : 1f)
                    * scopeScale;
                float invert = InvertY() ? -1f : 1f;
                _camera.AddLookDelta(
                    look.x * sensitivity,
                    look.y * sensitivity * invert);
            }
            _camera?.SetShoulderSide(_lookPreferences != null && _lookPreferences.LeftShoulder);

            // 松开 Alt 回正：冻结 AimPoint 直到相机回到保存角，到位后解冻。
            if (_recenterRemaining > 0f && !_freeLooking)
            {
                if (aiming || fireHeld)
                {
                    ExitFreeLookImmediate();               // 开火/ADS 立即退出，保持当前视角
                }
                else
                {
                    float dt = Mathf.Max(0f, elapseSeconds);
                    float yawDelta = Mathf.DeltaAngle(
                        _camera.LookYaw * Mathf.Rad2Deg, _savedLookYaw * Mathf.Rad2Deg) * Mathf.Deg2Rad;
                    float pitchDelta = _savedLookPitch - _camera.LookPitch;
                    float alpha = 1f - Mathf.Exp(-dt * FreeLookRecenterSharpness);
                    _camera.AddLookDelta(yawDelta * alpha, pitchDelta * alpha);
                    _recenterRemaining -= dt;
                    if (_recenterRemaining <= 0f)
                    {
                        _camera.SetLookAngles(_savedLookYaw, _savedLookPitch);
                        FreezeAim(false);
                    }
                }
            }

            if (!pointerLocked && (_freeLooking || _recenterRemaining > 0f)) ExitFreeLookImmediate();

            _aimBlend.Tick(aiming, elapseSeconds);

            // 指针锁定（TPS 输入形态）：控制中 = 锁定+隐藏（准心是唯一瞄准标示）；
            // 门被拦/视图未建/死亡 = 解锁恢复（模态要点按钮）。Cursor 唯一写者是 PointerLockService。
            if (pointerLocked) _pointer.Lock(); else _pointer.Unlock();
        }

        /// <summary>离场：依次尝试解冻、摘源、解锁和归还瞄准接管；保留首个异常，重复释放不重试。</summary>
        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true;
            ExceptionDispatchInfo failure = null;
            Exception pointerFailure = null;
            Exception aimBlendFailure = null;
            try { ExitSniperScope(); _scopeOverlay = null; }
            catch (Exception cleanupFailure)
            {
                if (failure == null) failure = ExceptionDispatchInfo.Capture(cleanupFailure);
            }
            try { ExitFreeLookImmediate(); }
            catch (Exception cleanupFailure) { failure = ExceptionDispatchInfo.Capture(cleanupFailure); }
            finally
            {
                _lookDevice = null;
                _aimPointOf = null;
                _lookDeltaOf = null;
            }
            try { _pointer.Unlock(); }
            catch (Exception cleanupFailure)
            {
                if (failure == null) failure = ExceptionDispatchInfo.Capture(cleanupFailure);
                else pointerFailure = cleanupFailure;
            }
            try { _aimBlend.Reset(); }
            catch (Exception cleanupFailure)
            {
                if (failure == null) failure = ExceptionDispatchInfo.Capture(cleanupFailure);
                else aimBlendFailure = cleanupFailure;
            }
            finally { _view = null; }
            if (failure == null) return;
            if (pointerFailure != null) failure.SourceException.Data[nameof(PointerLockService)] = pointerFailure;
            if (aimBlendFailure != null) failure.SourceException.Data[nameof(CameraAimBlendDriver)] = aimBlendFailure;
            failure.Throw();
        }

        /// <summary>
        /// 视角增量来源：设备源适配器的 NewInputIntentSource.LookDelta（像素）。
        /// </summary>
        private static Func<Vector2> LookDeltaOf(InputService input)
        {
            return input != null && input.Source is ILookDevice device
                ? () => device.LookDelta
                : null;
        }

        /// <summary>
        /// 瞄准点来源：**待上行输入帧**（InputService.Pending）的 AimPoint 三分量—— 与准心/开火/上行同一份事实（AimPoint 单口径）。
        /// </summary>
        private static Func<Vector3?> AimPointOf(InputService input)
        {
            if (input == null) return null;
            return () =>
            {
                SimInputFrame f = input.Pending;
                return (f.AimPointX != 0f || f.AimPointY != 0f || f.AimPointZ != 0f)
                    ? (Vector3?)new Vector3(f.AimPointX, f.AimPointY, f.AimPointZ)
                    : null;
            };
        }

        /// <summary>冻结/解冻 AimPoint（设备源写缓存点；解冻后下一帧恢复相机屏心）。</summary>
        private void FreezeAim(bool frozen)
        {
            if (_aimFrozen == frozen) return;
            _aimFrozen = frozen;
            _lookDevice?.SetAimFrozen(frozen);
        }

        /// <summary>立即退出自由观察：解冻、取消回正，相机保持当前视角（开火/ADS/死亡走这里）。</summary>
        private void ExitFreeLookImmediate()
        {
            _freeLooking = false;
            _recenterRemaining = 0f;
            FreezeAim(false);
        }

        /// <summary>本地是否阵亡（预测态锁存判据——<see cref="BattleEntityView.IsDead"/> 单源）。</summary>
        private bool IsLocalDead()
        {
            int slot = LocalSlot();
            return slot >= 0 && _view.IsDead(slot);
        }

        /// <summary>本地玩家是否处于瞄准态（右键 ADS）——喂 <see cref="ICameraService.SetAiming"/> 的语义源。</summary>
        private bool IsLocalAiming()
        {
            return _view != null && _view.LocalEntityId != 0
                && _view.TryGetSlot(_view.LocalEntityId, out int slot)
                && _view.IsAiming(slot);
        }

        /// <summary>玩家灵敏度倍率（未接入偏好 = 1.0，即纯机制常量）。</summary>
        private float SensitivityMultiplier() => _lookPreferences != null ? _lookPreferences.SensitivityMultiplier : 1f;

        /// <summary>玩家 ADS 倍率（未接入偏好 = 1.0，覆盖在机制收敛比之上）。</summary>
        private float AdsMultiplier() => _lookPreferences != null ? _lookPreferences.AdsScaleMultiplier : 1f;

        /// <summary>垂直视角是否反转（未接入偏好 = 不反转）。</summary>
        private bool InvertY() => _lookPreferences != null && _lookPreferences.InvertY;

        private int LocalSlot()
        {
            if (_view == null || _view.LocalEntityId == 0L) return -1;
            return _view.TryGetSlot(_view.LocalEntityId, out int slot) ? slot : -1;
        }

        private void UpdateSniperScope(bool pointerLocked, bool aiming)
        {
            int slot = LocalSlot();
            if (slot < 0 || !TryGetScopeSpec(slot, out int maxZoom, out bool boltAction))
            {
                if (_scoped) ExitSniperScope();
                return;
            }

            bool boltCycling = boltAction && _view.IsInFireCooldown(slot);
            if (boltCycling)
                _lookDevice?.ResetAimToggle();

            bool canScope = pointerLocked && aiming && !boltCycling
                && !_view.IsReloading(slot) && !_view.IsSwitchingWeapon(slot);

            if (canScope)
            {
                bool canSwitchZoom = maxZoom >= 8;
                if (!canSwitchZoom)
                {
                    _scopeZoom8x = false;
                }
                else if (_lookDevice != null)
                {
                    float scroll = _lookDevice.ScopeZoomScrollDelta;
                    if (scroll > 0.01f) _scopeZoom8x = true;
                    else if (scroll < -0.01f) _scopeZoom8x = false;
                }

                if (!_scoped)
                {
                    _scoped = true;
                    SetLocalRenderersHidden(slot, true);
                }

                _camera?.SetScopeFov(_scopeZoom8x ? Scope8xFov : Scope4xFov);
                _scopeOverlay?.SetScopeState(true, _scopeZoom8x ? 8 : 4, canSwitchZoom);
            }
            else if (_scoped)
            {
                ExitSniperScope();
            }
        }

        private bool TryGetScopeSpec(int slot, out int maxZoom, out bool boltAction)
        {
            maxZoom = 0;
            boltAction = false;
            if (_view == null || !_view.TryGetWeaponDefId(slot, out int defId)) return false;
            WeaponPresentationCatalog catalog = _weaponPresentation ?? WeaponPresentationCatalog.Default;
            if (!catalog.TryGet(defId, out WeaponVisualSpec spec) || spec.ScopeMaxZoom <= 0) return false;
            maxZoom = spec.ScopeMaxZoom;
            boltAction = spec.BoltAction;
            return true;
        }

        private void SetLocalRenderersHidden(int slot, bool hide)
        {
            if (hide)
            {
                RestoreLocalRenderers();
                if (_view != null && _view.TryGetView(slot, out GameObject go) && go != null)
                {
                    Renderer[] renderers = go.GetComponentsInChildren<Renderer>(includeInactive: false);
                    for (int i = 0; i < renderers.Length; i++)
                    {
                        if (!renderers[i].enabled) continue;
                        renderers[i].enabled = false;
                        _hiddenLocalRenderers.Add(renderers[i]);
                    }
                }
            }
            else
            {
                RestoreLocalRenderers();
            }
        }

        private void RestoreLocalRenderers()
        {
            for (int i = 0; i < _hiddenLocalRenderers.Count; i++)
            {
                if (_hiddenLocalRenderers[i] != null)
                    _hiddenLocalRenderers[i].enabled = true;
            }
            _hiddenLocalRenderers.Clear();
        }

        private void ExitSniperScope()
        {
            _scoped = false;
            RestoreLocalRenderers();
            _camera?.SetScopeFov(0f);
            _scopeOverlay?.SetScopeState(false, 4);
        }
    }

    /// <summary>
    /// TPS 相机视角数学（纯函数）：视角状态 → Cinemachine POV 轴角、恒定臂长俯仰弧。
    /// </summary>
    public static class TpsCameraMath
    {
        /// <summary>yaw（弧度）→ POV 水平轴（度，归一化到 [-180,180)）。</summary>
        public static float PovHorizontalDegrees(float yawRad)
            => NormalizeDegrees(yawRad * Mathf.Rad2Deg);

        /// <summary>pitch（弧度，正 = 上仰）→ POV 垂直轴（度，正 = 向下）。</summary>
        public static float PovVerticalDegrees(float pitchRad)
            => -pitchRad * Mathf.Rad2Deg;

        /// <summary>
        /// 恒定臂长俯仰弧：把相对枢轴的基准臂 (armY, armZ) 绕角色右轴旋转 -pitch × follow， 返回旋转后的 (y, z)。
        /// </summary>
        public static Vector2 PitchArm(float pitchRad, float follow, float armY, float armZ)
        {
            float arc = -pitchRad * follow;
            float cos = Mathf.Cos(arc);
            float sin = Mathf.Sin(arc);
            return new Vector2(
                armY * cos - armZ * sin,   // y
                armY * sin + armZ * cos);  // z
        }

        /// <summary>角度归一化到 [-180,180)。</summary>
        public static float NormalizeDegrees(float degrees)
            => Mathf.Repeat(degrees + 180f, 360f) - 180f;
    }
}
