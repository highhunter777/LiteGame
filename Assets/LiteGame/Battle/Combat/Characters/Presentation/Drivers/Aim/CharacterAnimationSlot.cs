using LiteGame.Battle.Combat.Characters.Presentation;
using LiteGame.Battle.Combat.Characters.Presentation.Drivers.Grip;
using LiteGame.Battle.Combat.Characters.Presentation.Drivers.Ik;
using LiteGame.Battle.Combat.Characters.Presentation.Profiles;
using LiteGame.Battle.Combat.Weapons.Presentation;
using System;
using System.Collections.Generic;
using LiteFramework.Core.Logging;
using LiteSim.Map;
using LiteSim.Pipeline;
using LiteSim.Weapon;
using UnityEngine;

namespace LiteGame.Battle.Combat.Characters.Presentation.Drivers.Aim
{
    /// <summary>单视图的参数写入、运动测量与姿态绑定；状态迁移由原生 Controller 持有。</summary>
    internal sealed class CharacterAnimationSlot : IDisposable
    {
        private static readonly int SpeedId = Animator.StringToHash(NativeAnimatorContract.Speed);
        private static readonly int MoveAngleId = Animator.StringToHash(NativeAnimatorContract.MoveAngle);
        private static readonly int MovingId = Animator.StringToHash(NativeAnimatorContract.IsMoving);
        private static readonly int CombatId = Animator.StringToHash(NativeAnimatorContract.CombatStance);
        private static readonly int DeadId = Animator.StringToHash(NativeAnimatorContract.IsDead);
        private static readonly int ReloadId = Animator.StringToHash(NativeAnimatorContract.IsReloading);
        private static readonly int SwitchingId = Animator.StringToHash(NativeAnimatorContract.IsSwitching);
        private static readonly int GroundedId = Animator.StringToHash(NativeAnimatorContract.IsGrounded);
        private static readonly int ClimbingId = Animator.StringToHash(NativeAnimatorContract.IsClimbing);
        private static readonly int MeleeId = Animator.StringToHash(NativeAnimatorContract.IsMelee);
        private static readonly int UpperAimId = Animator.StringToHash(NativeAnimatorContract.UpperAim);
        private static readonly int VerticalSpeedId = Animator.StringToHash(NativeAnimatorContract.VerticalSpeed);
        private static readonly int MeleeActionId = Animator.StringToHash(NativeAnimatorContract.MeleeAction);
        private static readonly int LocomotionRateId = Animator.StringToHash(NativeAnimatorContract.LocomotionRate);
        private static readonly int AimRateId = Animator.StringToHash(NativeAnimatorContract.AimRate);
        private static readonly int ReloadRateId = Animator.StringToHash(NativeAnimatorContract.ReloadRate);
        private static readonly int SwitchRateId = Animator.StringToHash(NativeAnimatorContract.SwitchRate);
        private static readonly int ClimbRateId = Animator.StringToHash(NativeAnimatorContract.ClimbRate);
        private const float UpperLayerBlendSeconds = 0.12f;
        private const float ShoulderBlendSeconds = 0.15f;
        private const float DefaultClimbTargetSeconds = 0.55f;
        private readonly Animator _animator;
        private readonly CharacterAnimatorPosture _posture;
        private readonly HumanoidIkRig _ikRig;
        private readonly WeaponHandIkDriver _weaponHandIk;
        private readonly SlotWeaponPresenter _weapons;
        private readonly float _walkSeconds;
        private readonly float _runSeconds;
        private readonly float _reloadSeconds;
        private readonly float _switchSeconds;
        private readonly float _climbSeconds;
        private readonly float _aimMoveSpeed;
        private readonly int _airUpperLayer;
        private readonly int _meleeUpperLayer;
        private readonly int _reloadLayer;
        private readonly int _equipLayer;
        private readonly bool _hasSwitchParams;
        private readonly bool _hasTraversalParams;
        private readonly bool _hasMeleeParams;
        private readonly bool _hasUpperAimParam;
        private float _airUpperLayerWeight;
        private float _meleeUpperLayerWeight;
        private float _reloadLayerWeight;
        private float _equipLayerWeight;
        private float _shoulderWeight;
        private float _leftAimGripWeight;
        private float _leftRunGripWeight;
        private float _rightIkWeight;
        private float _reloadActionWeight;
        private float _leftReloadActionWeight;
        private float _leftIkWeight;
        private float _footIkWeight;
        private bool _disposed;

        internal GameObject View { get; }
        internal CharacterMotionTracker Motion { get; } = new CharacterMotionTracker();
        internal bool IsAnimated => _animator != null;
        internal bool NeedsRebind => _animator != null && (_posture == null || (!_posture.enabled && !_posture.Faulted));
        internal Transform ActiveMuzzle => _weapons?.ActiveMuzzle ?? (View != null ? WeaponMounts.FindMuzzle(View.transform) : null);

        internal CharacterAnimationSlot(GameObject view, int index, WeaponGripCatalog catalog,
            Func<float> cameraPitchOf, Func<Vector3?> aimPointOf, float aimMoveSpeed,
            ref bool warnedMissingCatalog,
            WeaponPresentationCatalog weaponPresentation = null,
            IReadOnlyDictionary<int, GameObject> weaponPrefabs = null,
            IReadOnlyDictionary<string, RuntimeAnimatorController> archetypeControllers = null,
            MapData map = null)
        {
            View = view;
            _aimMoveSpeed = aimMoveSpeed;
            Motion.Remember(view.transform.position);
            Animator animator = view.GetComponent<Animator>();
            if (animator == null) return;
            if (!Validate(animator, out string failure))
            {
                Log.Warning($"slot {index} 原生动画降级：view「{view.name}」{failure}", LogTag.Anim);
                return;
            }
            _animator = animator;
            _walkSeconds = ClipSeconds(animator, NativeAnimatorContract.WalkClip);
            _runSeconds = ClipSeconds(animator, NativeAnimatorContract.RunClip);
            _reloadSeconds = ClipSeconds(animator, NativeAnimatorContract.ReloadClip);
            _switchSeconds = ClipSeconds(animator, NativeAnimatorContract.TakeGunClip);
            _climbSeconds = ClipSeconds(animator, NativeAnimatorContract.ClimbUpClip);
            _airUpperLayer = animator.GetLayerIndex(NativeAnimatorContract.AirUpperLayer);
            _meleeUpperLayer = animator.GetLayerIndex(NativeAnimatorContract.MeleeUpperLayer);
            _reloadLayer = animator.GetLayerIndex(NativeAnimatorContract.ReloadLayer);
            _equipLayer = animator.GetLayerIndex(NativeAnimatorContract.EquipLayer);
            AnimatorControllerParameter[] parameters = animator.parameters;
            _hasSwitchParams = Has(parameters, SwitchingId, AnimatorControllerParameterType.Bool)
                && Has(parameters, SwitchRateId, AnimatorControllerParameterType.Float);
            _hasTraversalParams = Has(parameters, GroundedId, AnimatorControllerParameterType.Bool)
                && Has(parameters, ClimbingId, AnimatorControllerParameterType.Bool)
                && Has(parameters, VerticalSpeedId, AnimatorControllerParameterType.Float);
            _hasMeleeParams = Has(parameters, MeleeActionId, AnimatorControllerParameterType.Int)
                && Has(parameters, MeleeId, AnimatorControllerParameterType.Bool);
            _hasUpperAimParam = Has(parameters, UpperAimId, AnimatorControllerParameterType.Bool);

            animator.applyRootMotion = false;
            animator.updateMode = AnimatorUpdateMode.UnscaledTime;
            animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            ResetAnimator();

            Transform socket = WeaponMounts.FindWeaponSocket(animator.transform);
            bool hasWeaponSocket = socket != null;
            SlotWeaponConstraints constraints = SlotWeaponConstraints.Create(
                animator, catalog, index, view, ref warnedMissingCatalog, hasWeaponSocket);

            Transform legacyWeaponRoot = !hasWeaponSocket && catalog != null
                ? animator.transform.Find(catalog.WeaponPath) : null;
            _ikRig = new HumanoidIkRig(animator);
            _weaponHandIk = new WeaponHandIkDriver(_ikRig, legacyWeaponRoot, ReloadFreeHand.Right);
            if (hasWeaponSocket)
            {
                _weapons = new SlotWeaponPresenter(animator, socket, weaponPresentation,
                    weaponPrefabs, archetypeControllers, _weaponHandIk);
            }
            _posture = animator.GetComponent<CharacterAnimatorPosture>()
                ?? animator.gameObject.AddComponent<CharacterAnimatorPosture>();
            _posture.Bind(constraints, cameraPitchOf, aimPointOf, animator, map, _weapons);
        }

        internal void OnFire() => _weapons?.OnFire();

        internal void Apply(float dt, bool snapshotDriven, bool local, bool aiming,
            bool firing, bool reloading, bool dead, float reloadTargetSeconds,
            int weaponDefId = -1, bool switching = false, float switchTargetSeconds = 0f,
            bool grounded = true, bool climbing = false, float verticalSpeed = 0f, int meleeAction = 0)
        {
            if (_disposed) throw new ObjectDisposedException(nameof(CharacterAnimationSlot));
            Vector3 position = View.transform.position;
            Motion.TryMeasure(position, View.transform.rotation, dt, snapshotDriven,
                out float speed, out bool moving, out float angle);
            Motion.Remember(position);
            if (_animator == null) return;

            _weapons?.Sync(weaponDefId, dt);
            bool isMelee = _weapons != null && string.Equals(_weapons.ActiveSpec.Archetype,
                WeaponCatalogPort.ArchetypeMelee, StringComparison.OrdinalIgnoreCase);
            bool isPistol = _weapons != null && string.Equals(_weapons.ActiveSpec.Archetype,
                "pistol", StringComparison.OrdinalIgnoreCase);

            _animator.SetFloat(SpeedId, speed);
            _animator.SetFloat(MoveAngleId, angle);
            _animator.SetBool(MovingId, moving);
            _animator.SetBool(CombatId, !dead && !climbing && !isMelee && (aiming || firing));
            _animator.SetBool(DeadId, dead);
            _animator.SetBool(ReloadId, !dead && !climbing && !isMelee && reloading && !switching);
            if (_hasTraversalParams)
            {
                _animator.SetBool(GroundedId, grounded || climbing);
                _animator.SetBool(ClimbingId, !dead && climbing);
                _animator.SetFloat(VerticalSpeedId, verticalSpeed);
                if (_climbSeconds > 0f)
                    _animator.SetFloat(ClimbRateId, Mathf.Clamp(_climbSeconds / DefaultClimbTargetSeconds, 0.5f, 2f));
            }
            if (_hasMeleeParams)
            {
                _animator.SetBool(MeleeId, !dead && !climbing && isMelee);
            }
            if (_hasSwitchParams)
            {
                _animator.SetBool(SwitchingId, !dead && !climbing && !isMelee && switching);
                _animator.SetFloat(SwitchRateId, switchTargetSeconds > 0f && _switchSeconds > 0f
                    ? Mathf.Clamp(_switchSeconds / switchTargetSeconds,
                        NativeAnimatorContract.SwitchRateMin, NativeAnimatorContract.SwitchRateMax) : 1f);
            }
            _animator.SetFloat(LocomotionRateId,
                LocomotionBlendMath.LocomotionRate(speed, _walkSeconds, _runSeconds));
            _animator.SetFloat(AimRateId, Mathf.Clamp(speed / _aimMoveSpeed,
                LocomotionBlendMath.AimStepRateMin, LocomotionBlendMath.AimStepRateMax));
            _animator.SetFloat(ReloadRateId, reloadTargetSeconds > 0f
                ? Mathf.Clamp(_reloadSeconds / reloadTargetSeconds,
                    NativeAnimatorContract.ReloadRateMin, NativeAnimatorContract.ReloadRateMax) : 1f);

            // 上半身持枪覆写层（AirUpper）：滞空瞄准/开火，或手枪瞄准/开火（含 AimWalk 移动）时淡入；持刀或攀爬时强制归零。
            float step = dt > 0f ? dt / UpperLayerBlendSeconds : 1f;
            if (_airUpperLayer >= 0)
            {
                bool airUpperActive = !dead && !climbing && !isMelee && (aiming || firing) && (!grounded || isPistol);
                if (_hasUpperAimParam)
                    _animator.SetBool(UpperAimId, airUpperActive);
                _airUpperLayerWeight = Mathf.MoveTowards(_airUpperLayerWeight, airUpperActive ? 1f : 0f, step * 1.5f);
                _animator.SetLayerWeight(_airUpperLayer, _airUpperLayerWeight);
            }

            // 近战挥刀双臂覆盖层（MeleeUpper）：挥砍期快速淡入，结束先将权重淡至 0 再切回 Empty，避免空 motion 拉成默认姿势。
            if (_meleeUpperLayer >= 0)
            {
                bool meleeUpperActive = !dead && !climbing && meleeAction != 0;
                _meleeUpperLayerWeight = Mathf.MoveTowards(_meleeUpperLayerWeight, meleeUpperActive ? 1f : 0f, step * 2.5f);
                _animator.SetLayerWeight(_meleeUpperLayer, _meleeUpperLayerWeight);
                if (_hasMeleeParams)
                {
                    if (meleeUpperActive)
                        _animator.SetInteger(MeleeActionId, meleeAction);
                    else if (_meleeUpperLayerWeight <= 0.01f)
                        _animator.SetInteger(MeleeActionId, 0);
                }
            }

            // 换弹层（ReloadUpper）与切枪纯双臂层（EquipArms）各自独立淡入淡出 0.12s，互不污染躯干姿态。
            bool hasSeparateEquipLayer = _equipLayer >= 0;
            bool reloadActive = !dead && !climbing && !isMelee && (hasSeparateEquipLayer
                ? (reloading && !switching)
                : (reloading || (switching && _hasSwitchParams)));
            _reloadLayerWeight = Mathf.MoveTowards(_reloadLayerWeight, reloadActive ? 1f : 0f, step);
            if (_reloadLayer >= 0) _animator.SetLayerWeight(_reloadLayer, _reloadLayerWeight);

            if (hasSeparateEquipLayer)
            {
                bool equipActive = !dead && !climbing && !isMelee && switching && _hasSwitchParams;
                _equipLayerWeight = Mathf.MoveTowards(_equipLayerWeight, equipActive ? 1f : 0f, step);
                _animator.SetLayerWeight(_equipLayer, _equipLayerWeight);
            }

            bool ikAlive = !dead && !switching && !climbing && !isMelee;
            // 独立挂点武器的双手 IK 在 LateUpdate 武器摆放/胸腔俯仰/贴墙收枪之后零延迟解析，关闭 RigBuilder 手部通道避免打架。
            if (_weapons != null)
                _weaponHandIk?.Update(false, false);
            else
                _weaponHandIk?.Update(ikAlive, ikAlive && reloading);
            _ikRig?.Tick(dt, HumanoidIkRig.DefaultBlendSeconds);

            // 战斗（瞄准/开火）与换弹时枪托贴肩（胸腔枢轴），其余时间武器随右手动画；
            // 切枪 TakeGun 进入前举段（nt >= 0.28）立即启左手 IK 接住真实护木，避免左手虚空扶枪；
            // 换弹拉栓窗（nt ∈ [0.20, 0.78]）将右手 IK 平滑引向每把枪自带的 Grip_ReloadAction 并同步拉动枪栓。
            AnimatorStateInfo reloadState = _reloadLayer >= 0
                ? _animator.GetCurrentAnimatorStateInfo(_reloadLayer) : default;
            int equipQueryLayer = hasSeparateEquipLayer ? _equipLayer : _reloadLayer;
            AnimatorStateInfo equipState = equipQueryLayer >= 0
                ? _animator.GetCurrentAnimatorStateInfo(equipQueryLayer) : default;
            float reloadNt = Mathf.Clamp01(reloadState.normalizedTime);
            float equipNt = Mathf.Clamp01(equipState.normalizedTime);

            ReloadFreeHand freeHand = _weaponHandIk?.FreeHandOnReload ?? ReloadFreeHand.Right;
            bool rightProceduralReload = freeHand == ReloadFreeHand.Right && _weapons?.ActiveReloadActionGrip != null;
            // 左手换弹（如手枪）：换弹期间退出肩托并放开右手 IK，使武器经 Grip_RightHand 紧随右手换弹动画运动。
            bool reloadFollowRightHand = reloading && freeHand == ReloadFreeHand.Left;
            bool shouldered = ikAlive && !reloadFollowRightHand && (aiming || firing || reloading);
            bool rightOnGrip = ikAlive && !reloadFollowRightHand && (!reloading || rightProceduralReload);
            bool takeGunCatchLeft = !dead && switching && equipState.IsName(NativeAnimatorContract.EquipState) && equipNt >= 0.28f;
            bool airFreeJump = !grounded && !climbing && !aiming && !firing && !reloading && !switching;
            bool leftOnGrip = (ikAlive && !airFreeJump && !(reloading && freeHand != ReloadFreeHand.Right)) || takeGunCatchLeft;

            float targetReloadAction = 0f;
            float targetLeftReloadAction = 0f;
            float boltPull = 0f;
            if (!dead && reloading && !switching && reloadState.IsName(NativeAnimatorContract.ReloadState))
            {
                if (rightProceduralReload)
                {
                    float actionIn = Mathf.InverseLerp(0.20f, 0.30f, reloadNt);
                    float actionOut = 1f - Mathf.InverseLerp(0.68f, 0.78f, reloadNt);
                    targetReloadAction = Mathf.Clamp01(Mathf.Min(actionIn, actionOut));
                    boltPull = reloadNt < 0.50f
                        ? Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.32f, 0.50f, reloadNt))
                        : 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.50f, 0.66f, reloadNt));
                }
                else if (freeHand == ReloadFreeHand.Left && _weapons?.ActiveReloadActionGrip != null)
                {
                    // 左手换弹（手枪）：腰间取弹匣阶段保持原动画，送弹匣推入窗（nt ∈ [0.38, 0.78]）平滑引导左手精准对准弹匣底。
                    float leftIn = Mathf.InverseLerp(0.38f, 0.56f, reloadNt);
                    float leftOut = 1f - Mathf.InverseLerp(0.68f, 0.78f, reloadNt);
                    targetLeftReloadAction = Mathf.Clamp01(Mathf.Min(leftIn, leftOut));
                    if (reloadNt >= 0.70f && reloadNt <= 0.86f)
                    {
                        boltPull = reloadNt < 0.78f
                            ? Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.70f, 0.78f, reloadNt))
                            : 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.78f, 0.86f, reloadNt));
                    }
                }
            }
            _weapons?.SetReloadPartCycle(boltPull);

            float shoulderStep = dt > 0f ? dt / ShoulderBlendSeconds : 1f;
            float runWeight = Mathf.InverseLerp(LocomotionBlendMath.WalkFullMps, LocomotionBlendMath.RunFullMps, speed);
            float targetLeftAimGrip = shouldered ? 1f : runWeight;
            float targetLeftRunGrip = !shouldered && moving ? 1f : 0f;
            _shoulderWeight = Mathf.MoveTowards(_shoulderWeight, shouldered ? 1f : 0f, shoulderStep);
            _leftAimGripWeight = Mathf.MoveTowards(_leftAimGripWeight, targetLeftAimGrip, shoulderStep);
            _leftRunGripWeight = Mathf.MoveTowards(_leftRunGripWeight, targetLeftRunGrip, shoulderStep);
            _rightIkWeight = Mathf.MoveTowards(_rightIkWeight, rightOnGrip ? 1f : 0f, step);
            _reloadActionWeight = Mathf.MoveTowards(_reloadActionWeight, targetReloadAction, step * 1.5f);
            _leftReloadActionWeight = Mathf.MoveTowards(_leftReloadActionWeight, targetLeftReloadAction, step * 2.0f);
            _leftIkWeight = Mathf.MoveTowards(_leftIkWeight, leftOnGrip ? 1f : 0f, step);

            float _footTarget = !dead && grounded && !climbing
                ? 1f - Mathf.InverseLerp(0.15f, 1.2f, speed)
                : 0f;
            _footIkWeight = Mathf.MoveTowards(_footIkWeight, _footTarget, step * 1.2f);
            _posture.SetFootIkWeight(_footIkWeight, dt);

            bool bindRightHandGrip = !dead && !isMelee && reloading && (_weaponHandIk?.RightHandHoldsWeaponDuringReload == true);
            _posture.SetFacts(local, !dead && !isMelee && aiming, !dead && !isMelee && firing, bindRightHandGrip);
            if (_weapons != null)
            {
                // 枪口对齐权重随 _shoulderWeight 平滑淡出/淡入（0.15s），切枪不硬跳、不掰胸。
                _posture.SetWeaponWeights(_shoulderWeight, _rightIkWeight, _leftIkWeight,
                    allowWallPullback: ikAlive && !reloading, dt: dt,
                    reloadActionWeight: _reloadActionWeight,
                    weaponAimWeight: _shoulderWeight,
                    leftAimGripWeight: _leftAimGripWeight,
                    leftReloadActionWeight: _leftReloadActionWeight,
                    leftRunGripWeight: _leftRunGripWeight);
            }
        }

        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true;
            try
            {
                _weapons?.Dispose();
                _ikRig?.Dispose();
                if (_posture != null) _posture.Unbind();
            }
            finally
            {
                if (_animator != null) ResetAnimator();
            }
        }

        private void ResetAnimator()
        {
            _animator.Rebind();
            foreach (AnimatorControllerParameter parameter in _animator.parameters)
            {
                switch (parameter.type)
                {
                    case AnimatorControllerParameterType.Bool:
                        _animator.SetBool(parameter.nameHash, parameter.defaultBool);
                        break;
                    case AnimatorControllerParameterType.Float:
                        _animator.SetFloat(parameter.nameHash, parameter.defaultFloat);
                        break;
                    case AnimatorControllerParameterType.Int:
                        _animator.SetInteger(parameter.nameHash, parameter.defaultInt);
                        break;
                    case AnimatorControllerParameterType.Trigger:
                        _animator.ResetTrigger(parameter.nameHash);
                        break;
                }
            }
            _animator.SetFloat(LocomotionRateId, 1f);
            _animator.SetFloat(AimRateId, 1f);
            _animator.SetFloat(ReloadRateId, 1f);
            int body = _animator.GetLayerIndex(NativeAnimatorContract.BaseLayer);
            int airUpper = _animator.GetLayerIndex(NativeAnimatorContract.AirUpperLayer);
            int meleeUpper = _animator.GetLayerIndex(NativeAnimatorContract.MeleeUpperLayer);
            int upper = _animator.GetLayerIndex(NativeAnimatorContract.ReloadLayer);
            int equip = _animator.GetLayerIndex(NativeAnimatorContract.EquipLayer);
            _animator.SetLayerWeight(body, 1f);
            if (airUpper >= 0) _animator.SetLayerWeight(airUpper, 0f);
            if (meleeUpper >= 0) _animator.SetLayerWeight(meleeUpper, 0f);
            _animator.SetLayerWeight(upper, 0f);   // 换弹层平时关闭（空状态无 motion，开权重会洗掉上半身姿势）
            if (equip >= 0) _animator.SetLayerWeight(equip, 0f);
            if (!_animator.isActiveAndEnabled) return;
            _animator.Play(NativeAnimatorContract.BaseLayer + "." + NativeAnimatorContract.LocomotionState, body, 0f);
            if (airUpper >= 0) _animator.Play(NativeAnimatorContract.AirUpperLayer + "." + NativeAnimatorContract.EmptyState, airUpper, 0f);
            if (meleeUpper >= 0) _animator.Play(NativeAnimatorContract.MeleeUpperLayer + "." + NativeAnimatorContract.EmptyState, meleeUpper, 0f);
            _animator.Play(NativeAnimatorContract.ReloadLayer + "." + NativeAnimatorContract.EmptyState, upper, 0f);
            if (equip >= 0) _animator.Play(NativeAnimatorContract.EquipLayer + "." + NativeAnimatorContract.EmptyState, equip, 0f);
            _animator.Update(0f);
        }

        private static bool Validate(Animator animator, out string failure)
        {
            if (animator.runtimeAnimatorController == null)
            {
                failure = "缺 Controller";
                return false;
            }
            if (animator.GetLayerIndex(NativeAnimatorContract.BaseLayer) < 0
                || animator.GetLayerIndex(NativeAnimatorContract.ReloadLayer) < 0)
            {
                failure = "Controller 缺产品层";
                return false;
            }
            AnimatorControllerParameter[] parameters = animator.parameters;
            if (!Has(parameters, SpeedId, AnimatorControllerParameterType.Float)
                || !Has(parameters, MoveAngleId, AnimatorControllerParameterType.Float)
                || !Has(parameters, MovingId, AnimatorControllerParameterType.Bool)
                || !Has(parameters, CombatId, AnimatorControllerParameterType.Bool)
                || !Has(parameters, DeadId, AnimatorControllerParameterType.Bool)
                || !Has(parameters, ReloadId, AnimatorControllerParameterType.Bool)
                || !Has(parameters, LocomotionRateId, AnimatorControllerParameterType.Float)
                || !Has(parameters, AimRateId, AnimatorControllerParameterType.Float)
                || !Has(parameters, ReloadRateId, AnimatorControllerParameterType.Float))
            {
                failure = "Controller 参数契约不完整";
                return false;
            }
            if (ClipSeconds(animator, NativeAnimatorContract.WalkClip) <= 0f
                || ClipSeconds(animator, NativeAnimatorContract.RunClip) <= 0f
                || ClipSeconds(animator, NativeAnimatorContract.ReloadClip) <= 0f)
            {
                failure = "Controller 缺 Walk/Run/Reload 片段";
                return false;
            }
            failure = null;
            return true;
        }

        private static bool Has(AnimatorControllerParameter[] parameters, int id,
            AnimatorControllerParameterType type)
        {
            foreach (AnimatorControllerParameter parameter in parameters)
                if (parameter.nameHash == id && parameter.type == type) return true;
            return false;
        }

        private static float ClipSeconds(Animator animator, string name)
        {
            foreach (AnimationClip clip in animator.runtimeAnimatorController.animationClips)
                if (clip != null && clip.name == name) return clip.length;
            return 0f;
        }
    }
}
