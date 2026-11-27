using LiteGame.Battle.World.View.Presentation.Entities;

namespace LiteGame.Battle.Combat.Characters.Presentation.Profiles
{
    /// <summary>角色原生 Animator 的产品资源、参数与状态单源；控制器构建器直接引用本契约。</summary>
    public static class NativeAnimatorContract
    {
        public const string ControllerPath = "Assets/LiteGame/Battle/Content/Characters/CombatGirls.controller";
        public const string ShotgunOverridePath = "Assets/LiteGame/Battle/Content/Characters/CombatGirls_Shotgun.overrideController";
        public const string MeleeOverridePath = "Assets/LiteGame/Battle/Content/Characters/CombatGirls_Melee.overrideController";
        public const string PistolOverridePath = "Assets/LiteGame/Battle/Content/Characters/CombatGirls_Pistol.overrideController";
        public const string ViewPrefabPath = BattleEntityView.DefaultEntityPrefab;
        public const string UpperBodyMaskPath = "Assets/LiteGame/Battle/Content/Characters/ReloadUpper.mask";
        public const string EquipArmsMaskPath = "Assets/LiteGame/Battle/Content/Characters/EquipArms.mask";

        /// <summary>产品动画源：拷贝自角色包的 Humanoid fbx，片段按 fbx 内的同名 clip 取用（保留肌肉数据）。</summary>
        public const string ClipsRoot = "Assets/LiteGame/Battle/Content/Characters/Fbx";
        public const string NormalClipsRoot = ClipsRoot + "/Normal";
        public const string AimingClipsRoot = ClipsRoot + "/Aiming";
        public const string TraversalClipsRoot = ClipsRoot + "/Traversal";

        /// <summary>角色骨架 avatar 源：与原始包一致（包内 prefab 全部共用这一份），换成别的 avatar 会绑定错位。</summary>
        public const string AvatarModelPath = "Assets/LiteGame/Battle/Content/Characters/Fbx/Model/Humanoid_F.fbx";
        public const string ReferenceClip = AimIdleClip;
        public const float TransitionSeconds = 0.12f;
        public const float ReloadRateMin = 0.25f;
        public const float ReloadRateMax = 2f;
        public const float SwitchRateMin = 0.5f;
        public const float SwitchRateMax = 3f;

        public const string Speed = "Speed";
        public const string MoveAngle = "MoveAngle";
        public const string IsMoving = "IsMoving";
        public const string CombatStance = "CombatStance";
        public const string IsDead = "IsDead";
        public const string IsReloading = "IsReloading";
        public const string IsSwitching = "IsSwitching";
        public const string IsGrounded = "IsGrounded";
        public const string IsClimbing = "IsClimbing";
        public const string IsMelee = "IsMelee";
        public const string UpperAim = "UpperAim";
        public const string VerticalSpeed = "VerticalSpeed";
        public const string MeleeAction = "MeleeAction";
        public const string LocomotionRate = "LocomotionRate";
        public const string AimRate = "AimRate";
        public const string ReloadRate = "ReloadRate";
        public const string SwitchRate = "SwitchRate";
        public const string ClimbRate = "ClimbRate";
        public const string MeleeHeavyRate = "MeleeHeavyRate";

        public const string BaseLayer = "Base";
        public const string AirUpperLayer = "AirUpper";
        public const string MeleeUpperLayer = "MeleeUpper";
        public const string ReloadLayer = "ReloadUpper";
        public const string EquipLayer = "EquipArms";
        public const string LocomotionState = "Locomotion";
        public const string CombatIdleState = "CombatIdle";
        public const string CombatMoveState = "CombatMove";
        public const string MeleeMoveState = "MeleeMove";
        public const string JumpStartState = "JumpStart";
        public const string JumpLoopState = "JumpLoop";
        public const string ClimbUpState = "ClimbUp";
        public const string MeleeLightAState = "MeleeLightA";
        public const string MeleeLightBState = "MeleeLightB";
        public const string MeleeHeavyState = "MeleeHeavy";
        public const string AirAimState = "AirAim";
        public const string DeathState = "Death";
        public const string ReloadState = "Reload";
        public const string EquipState = "Equip";
        public const string EmptyState = "Empty";

        public const string IdleClip = "Idle";
        public const string WalkClip = "Walk";
        public const string RunClip = "Run";
        public const string AimIdleClip = "AimIdle";
        public const string ReloadClip = "Reload";
        public const string TakeGunClip = "TakeGun";
        public const string DeathClip = "Die2";
        public const string AimForwardClip = "AimWalk_F";
        public const string AimRightClip = "AimWalk_R";
        public const string AimBackClip = "AimWalk_B";
        public const string AimLeftClip = "AimWalk_L";
        public const string JumpStartClip = "Anim_Jump_Std_Start";
        public const string JumpLoopClip = "Anim_Jump_Std_Loop";
        public const string ClimbUpClip = "Anim_ClimbUp_1m_InPlace";
        public const string MeleeLightAClip = "Anim_Sword_ComboA";
        public const string MeleeLightBClip = "Anim_Sword_ComboB";
        public const string MeleeHeavyClip = "Anim_Sword_Dash";
        public const string MeleeIdleClip = "Anim_Melee_Idle";
        public const string MeleeWalkClip = "Anim_Melee_Walk";
        public const string MeleeRunClip = "Anim_Melee_Sprint";
        public const string MeleeRunFClip = "Anim_Hbm_Run_F";
        public const string MeleeRunFRClip = "Anim_Hbm_Run_FR";
        public const string MeleeRunRClip = "Anim_Hbm_Run_R";
        public const string MeleeRunBRClip = "Anim_Hbm_Run_BR";
        public const string MeleeRunBClip = "Anim_Hbm_Run_B";
        public const string MeleeRunBLClip = "Anim_Hbm_Run_BL";
        public const string MeleeRunLClip = "Anim_Hbm_Run_L";
        public const string MeleeRunFLClip = "Anim_Hbm_Run_FL";
        public const string PistolIdleClip = "Anim_Pistol_Idle";
        public const string PistolAimClip = "Anim_Pistol_Aim";
        public const string PistolReloadClip = "Anim_Pistol_Reload";

        /// <summary>按武器握持原型返回对应的覆写控制器路径（默认步枪原型使用主控制器返回 null）。</summary>
        public static string OverrideControllerPathOf(string archetype)
        {
            if (string.Equals(archetype, "shotgun", System.StringComparison.OrdinalIgnoreCase))
                return ShotgunOverridePath;
            if (string.Equals(archetype, "melee", System.StringComparison.OrdinalIgnoreCase))
                return MeleeOverridePath;
            if (string.Equals(archetype, "pistol", System.StringComparison.OrdinalIgnoreCase))
                return PistolOverridePath;
            return null;
        }

        /// <summary>片段名 → fbx 相对路径（相对 <see cref="ClipsRoot"/>）；目标片段名即 fbx 内同名 clip。</summary>
        public static readonly System.Collections.Generic.IReadOnlyDictionary<string, string> ClipSources =
            new System.Collections.Generic.Dictionary<string, string>(System.StringComparer.Ordinal)
            {
                { IdleClip, NormalClipsRoot + "/Idle.fbx" },
                { WalkClip, NormalClipsRoot + "/Walk.fbx" },
                { RunClip, NormalClipsRoot + "/Run.fbx" },
                { ReloadClip, AimingClipsRoot + "/Reload.fbx" },
                { TakeGunClip, NormalClipsRoot + "/TakeGun.fbx" },
                { DeathClip, NormalClipsRoot + "/Die2.fbx" },
                { AimIdleClip, AimingClipsRoot + "/AimIdle.fbx" },
                { AimForwardClip, AimingClipsRoot + "/AimWalk_F.fbx" },
                { AimRightClip, AimingClipsRoot + "/AimWalk_R.fbx" },
                { AimBackClip, AimingClipsRoot + "/AimWalk_B.fbx" },
                { AimLeftClip, AimingClipsRoot + "/AimWalk_L.fbx" },
                { JumpStartClip, TraversalClipsRoot + "/Anim_Jump_Std_Start.anim" },
                { JumpLoopClip, TraversalClipsRoot + "/Anim_Jump_Std_Loop.anim" },
                { ClimbUpClip, TraversalClipsRoot + "/Anim_ClimbUp_1m_InPlace.anim" },
                { MeleeLightAClip, TraversalClipsRoot + "/Anim_Sword_ComboA.anim" },
                { MeleeLightBClip, TraversalClipsRoot + "/Anim_Sword_ComboB.anim" },
                { MeleeHeavyClip, TraversalClipsRoot + "/Anim_Sword_Dash.anim" },
                { MeleeIdleClip, TraversalClipsRoot + "/Anim_Melee_Idle.anim" },
                { MeleeWalkClip, TraversalClipsRoot + "/Anim_Melee_Walk.anim" },
                { MeleeRunClip, TraversalClipsRoot + "/Anim_Melee_Sprint.anim" },
                { MeleeRunFClip, TraversalClipsRoot + "/Anim_Hbm_Run_F.anim" },
                { MeleeRunFRClip, TraversalClipsRoot + "/Anim_Hbm_Run_FR.anim" },
                { MeleeRunRClip, TraversalClipsRoot + "/Anim_Hbm_Run_R.anim" },
                { MeleeRunBRClip, TraversalClipsRoot + "/Anim_Hbm_Run_BR.anim" },
                { MeleeRunBClip, TraversalClipsRoot + "/Anim_Hbm_Run_B.anim" },
                { MeleeRunBLClip, TraversalClipsRoot + "/Anim_Hbm_Run_BL.anim" },
                { MeleeRunLClip, TraversalClipsRoot + "/Anim_Hbm_Run_L.anim" },
                { MeleeRunFLClip, TraversalClipsRoot + "/Anim_Hbm_Run_FL.anim" },
                { PistolIdleClip, TraversalClipsRoot + "/Anim_Pistol_Idle.anim" },
                { PistolAimClip, TraversalClipsRoot + "/Anim_Pistol_Aim.anim" },
                { PistolReloadClip, TraversalClipsRoot + "/Anim_Pistol_Reload.anim" },
            };
    }
}
