using LiteGame.Battle.View.Entities;

namespace LiteGame.Battle.Characters.Profiles
{
    /// <summary>角色原生 Animator 的产品资源、参数与状态单源；控制器构建器直接引用本契约。</summary>
    public static class NativeAnimatorContract
    {
        public const string ControllerPath = "Assets/LiteGame/Battle/Content/Characters/CombatGirls.controller";
        public const string SourceControllerPath = "Assets/ThirdParty/CombatGirlsCharacterPack/RifleGirl/Animations/Rifle_Controller.controller";
        public const string ViewPrefabPath = SimView.DefaultEntityPrefab;
        public const string UpperBodyMaskPath = "Assets/LiteGame/Battle/Content/Characters/ReloadUpper.mask";
        public const string ClipsPath = "Assets/LiteGame/Battle/Content/Characters/Clips";
        public const string ReferenceClip = AimIdleClip;
        public const float TransitionSeconds = 0.12f;
        public const float ReloadRateMin = 0.5f;
        public const float ReloadRateMax = 2f;

        public const string Speed = "Speed";
        public const string MoveAngle = "MoveAngle";
        public const string IsMoving = "IsMoving";
        public const string CombatStance = "CombatStance";
        public const string IsDead = "IsDead";
        public const string IsReloading = "IsReloading";
        public const string LocomotionRate = "LocomotionRate";
        public const string AimRate = "AimRate";
        public const string ReloadRate = "ReloadRate";

        public const string BaseLayer = "Base";
        public const string ReloadLayer = "ReloadUpper";
        public const string LocomotionState = "Locomotion";
        public const string CombatIdleState = "CombatIdle";
        public const string CombatMoveState = "CombatMove";
        public const string DeathState = "Death";
        public const string ReloadState = "Reload";
        public const string EmptyState = "Empty";

        public const string IdleClip = "Idle";
        public const string WalkClip = "Walk";
        public const string RunClip = "Run";
        public const string AimIdleClip = "AimIdle";
        public const string ReloadClip = "Reload";
        public const string DeathClip = "Die2";
        public const string AimForwardClip = "AimWalk_F";
        public const string AimRightClip = "AimWalk_R";
        public const string AimBackClip = "AimWalk_B";
        public const string AimLeftClip = "AimWalk_L";
    }
}
