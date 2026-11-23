using LiteGame.Battle.World.View.Presentation.Entities;

namespace LiteGame.Battle.Combat.Characters.Presentation.Profiles
{
    /// <summary>角色原生 Animator 的产品资源、参数与状态单源；控制器构建器直接引用本契约。</summary>
    public static class NativeAnimatorContract
    {
        public const string ControllerPath = "Assets/LiteGame/Battle/Content/Characters/CombatGirls.controller";
        public const string ViewPrefabPath = BattleEntityView.DefaultEntityPrefab;
        public const string UpperBodyMaskPath = "Assets/LiteGame/Battle/Content/Characters/ReloadUpper.mask";

        /// <summary>产品动画源：拷贝自角色包的 Humanoid fbx，片段按 fbx 内的同名 clip 取用（保留肌肉数据）。</summary>
        public const string ClipsRoot = "Assets/LiteGame/Battle/Content/Characters/Fbx";
        public const string NormalClipsRoot = ClipsRoot + "/Normal";
        public const string AimingClipsRoot = ClipsRoot + "/Aiming";

        /// <summary>角色骨架 avatar 源：与原始包一致（包内 prefab 全部共用这一份），换成别的 avatar 会绑定错位。</summary>
        public const string AvatarModelPath = "Assets/LiteGame/Battle/Content/Characters/Fbx/Model/Humanoid_F.fbx";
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

        /// <summary>片段名 → fbx 相对路径（相对 <see cref="ClipsRoot"/>）；目标片段名即 fbx 内同名 clip。</summary>
        public static readonly System.Collections.Generic.IReadOnlyDictionary<string, string> ClipSources =
            new System.Collections.Generic.Dictionary<string, string>(System.StringComparer.Ordinal)
            {
                { IdleClip, NormalClipsRoot + "/Idle.fbx" },
                { WalkClip, NormalClipsRoot + "/Walk.fbx" },
                { RunClip, NormalClipsRoot + "/Run.fbx" },
                { ReloadClip, AimingClipsRoot + "/Reload.fbx" },
                { DeathClip, NormalClipsRoot + "/Die2.fbx" },
                { AimIdleClip, AimingClipsRoot + "/AimIdle.fbx" },
                { AimForwardClip, AimingClipsRoot + "/AimWalk_F.fbx" },
                { AimRightClip, AimingClipsRoot + "/AimWalk_R.fbx" },
                { AimBackClip, AimingClipsRoot + "/AimWalk_B.fbx" },
                { AimLeftClip, AimingClipsRoot + "/AimWalk_L.fbx" },
            };
    }
}
