namespace LiteSim.Movement
{
    /// <summary>
    /// 移动数值实例（`tbmovement` 单行表）：与 <see cref="CombatConfig"/> 同规——**按值传递**、 构造后不得再改。
    /// </summary>
    public struct MovementConfig
    {
        private const float DefaultWalkSpeed = 2.5f;
        private const float DefaultRunSpeed = 5f;
        private const float DefaultSprintSpeed = 7.5f;
        private const float DefaultAcceleration = 25f;
        private const float DefaultSprintDuration = 2f;
        private const float DefaultSlideSpeed = 9f;
        private const float DefaultSlideFriction = 8f;
        private const float DefaultSlideTurnPenalty = 0.5f;
        private const float DefaultAirControl = 0.35f;
        private const float DefaultGravity = -20f;
        private const float DefaultJumpSpeed = 7f;
        private const int DefaultDoubleJumpCount = 0;
        private const float DefaultDoubleJumpSpeed = 7f;
        private const float DefaultGrappleDistance = 30f;
        private const float DefaultGrappleSpeed = 20f;
        private const float DefaultGrappleCooldown = 8f;
        private const float DefaultBlinkDistance = 10f;
        private const float DefaultBlinkCooldown = 10f;
        private const float DefaultStepUpHeight = 0.3f;
        private const float DefaultClimbMinHeight = 0.55f;
        private const float DefaultClimbMaxHeight = 2.25f;
        private const float DefaultClimbProbeDist = 0.65f;
        private const float DefaultClimbDurationSec = 0.55f;

        // ---- 基础移速（软上限——硬护栏见 CombatConfigPort.HardMaxSpeed） ----
        public float WalkSpeed;
        public float RunSpeed;
        public float SprintSpeed;
        public float Acceleration;
        public float SprintDuration;

        // ---- 滑铲 ----
        public float SlideSpeed;
        public float SlideFriction;
        public float SlideTurnPenalty;

        // ---- 空中 / 跳跃 ----
        public float AirControl;
        public float Gravity;
        public float JumpSpeed;
        public int DoubleJumpCount;
        public float DoubleJumpSpeed;

        // ---- 位移技能（钩爪 / 闪现） ----
        public float GrappleDistance;
        public float GrappleSpeed;
        public float GrappleCooldown;
        public float BlinkDistance;
        public float BlinkCooldown;

        // ---- 自动跨步 / 攀爬 ----
        public float StepUpHeight;
        public float ClimbMinHeight;
        public float ClimbMaxHeight;
        public float ClimbProbeDist;
        public float ClimbDurationSec;

        /// <summary>构造（字段顺序与 tbmovement 单行表一致）。</summary>
        public MovementConfig(float walkSpeed, float runSpeed, float sprintSpeed, float acceleration,
            float sprintDuration, float slideSpeed, float slideFriction, float slideTurnPenalty,
            float airControl, float gravity, float jumpSpeed, int doubleJumpCount, float doubleJumpSpeed,
            float grappleDistance, float grappleSpeed, float grappleCooldown,
            float blinkDistance, float blinkCooldown,
            float stepUpHeight = DefaultStepUpHeight,
            float climbMinHeight = DefaultClimbMinHeight,
            float climbMaxHeight = DefaultClimbMaxHeight,
            float climbProbeDist = DefaultClimbProbeDist,
            float climbDurationSec = DefaultClimbDurationSec)
        {
            WalkSpeed = walkSpeed;
            RunSpeed = runSpeed;
            SprintSpeed = sprintSpeed;
            Acceleration = acceleration;
            SprintDuration = sprintDuration;
            SlideSpeed = slideSpeed;
            SlideFriction = slideFriction;
            SlideTurnPenalty = slideTurnPenalty;
            AirControl = airControl;
            Gravity = gravity;
            JumpSpeed = jumpSpeed;
            DoubleJumpCount = doubleJumpCount;
            DoubleJumpSpeed = doubleJumpSpeed;
            GrappleDistance = grappleDistance;
            GrappleSpeed = grappleSpeed;
            GrappleCooldown = grappleCooldown;
            BlinkDistance = blinkDistance;
            BlinkCooldown = blinkCooldown;
            StepUpHeight = stepUpHeight;
            ClimbMinHeight = climbMinHeight;
            ClimbMaxHeight = climbMaxHeight;
            ClimbProbeDist = climbProbeDist;
            ClimbDurationSec = climbDurationSec;
        }

        /// <summary>表装面默认值（属性而非静态字段——同 <see cref="CombatConfig.Default"/> 防共享可变存储）。</summary>
        public static MovementConfig Default => new MovementConfig(
            DefaultWalkSpeed, DefaultRunSpeed, DefaultSprintSpeed, DefaultAcceleration, DefaultSprintDuration,
            DefaultSlideSpeed, DefaultSlideFriction, DefaultSlideTurnPenalty,
            DefaultAirControl, DefaultGravity, DefaultJumpSpeed, DefaultDoubleJumpCount, DefaultDoubleJumpSpeed,
            DefaultGrappleDistance, DefaultGrappleSpeed, DefaultGrappleCooldown,
            DefaultBlinkDistance, DefaultBlinkCooldown,
            DefaultStepUpHeight, DefaultClimbMinHeight, DefaultClimbMaxHeight,
            DefaultClimbProbeDist, DefaultClimbDurationSec);
    }
}
