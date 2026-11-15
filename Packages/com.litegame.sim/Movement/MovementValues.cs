namespace LiteSim.Movement
{
    /// <summary>
    /// 移动数值实例（`tbmovementconfig` 单行表）：与 <see cref="CombatValues"/> 同规——**按值传递**、 构造后不得再改。
    /// </summary>
    public struct MovementValues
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
        private const float DefaultJumpSpeed = 8f;
        private const int DefaultDoubleJumpCount = 1;
        private const float DefaultDoubleJumpSpeed = 7f;
        private const float DefaultGrappleDistance = 30f;
        private const float DefaultGrappleSpeed = 20f;
        private const float DefaultGrappleCooldown = 8f;
        private const float DefaultBlinkDistance = 10f;
        private const float DefaultBlinkCooldown = 10f;

        // ---- 基础移速（软上限——硬护栏见 CombatConfig.HardMaxSpeed） ----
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

        /// <summary>构造（字段顺序与 tbmovementconfig 单行表一致）。</summary>
        public MovementValues(float walkSpeed, float runSpeed, float sprintSpeed, float acceleration,
            float sprintDuration, float slideSpeed, float slideFriction, float slideTurnPenalty,
            float airControl, float gravity, float jumpSpeed, int doubleJumpCount, float doubleJumpSpeed,
            float grappleDistance, float grappleSpeed, float grappleCooldown,
            float blinkDistance, float blinkCooldown)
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
        }

        /// <summary>表装面默认值（属性而非静态字段——同 <see cref="CombatValues.Default"/> 防共享可变存储）。</summary>
        public static MovementValues Default => new MovementValues(
            DefaultWalkSpeed, DefaultRunSpeed, DefaultSprintSpeed, DefaultAcceleration, DefaultSprintDuration,
            DefaultSlideSpeed, DefaultSlideFriction, DefaultSlideTurnPenalty,
            DefaultAirControl, DefaultGravity, DefaultJumpSpeed, DefaultDoubleJumpCount, DefaultDoubleJumpSpeed,
            DefaultGrappleDistance, DefaultGrappleSpeed, DefaultGrappleCooldown,
            DefaultBlinkDistance, DefaultBlinkCooldown);
    }
}
