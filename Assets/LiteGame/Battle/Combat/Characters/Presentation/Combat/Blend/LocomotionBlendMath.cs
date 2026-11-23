using System;

namespace LiteGame.Battle.Combat.Characters.Presentation.Combat.Blend
{
    /// <summary>产品移动锚点、迟滞与步频；原生 BlendTree 消费相同锚点。</summary>
    public static class LocomotionBlendMath
    {
        public const float IdleBelowMps = 0.5f;
        public const float WalkFullMps = 2.5f;
        public const float RunFullMps = 4.5f;
        public const float WalkNaturalMps = 2.5f;
        public const float RunNaturalMps = 5f;
        public const float PhaseRateMin = 0.4f;
        public const float PhaseRateMax = 2.2f;
        public const float AimStepRateMin = 1f;
        public const float AimStepRateMax = 2f;
        public const float AimMoveEnterMps = 0.6f;
        public const float AimMoveExitMps = 0.3f;

        public static bool UpdateLatch(bool previousMoving, float speed)
            => previousMoving ? speed > AimMoveExitMps : speed >= AimMoveEnterMps;

        /// <summary>步态子片段以一秒周期构建，状态倍率为共同相位速率；静止保持一倍。</summary>
        public static float LocomotionRate(float speed, float walkSeconds, float runSeconds)
        {
            float walkWeight;
            float runWeight;
            if (speed <= IdleBelowMps) return 1f;
            if (speed < WalkFullMps)
            {
                walkWeight = (speed - IdleBelowMps) / (WalkFullMps - IdleBelowMps);
                runWeight = 0f;
            }
            else if (speed < RunFullMps)
            {
                runWeight = (speed - WalkFullMps) / (RunFullMps - WalkFullMps);
                walkWeight = 1f - runWeight;
            }
            else
            {
                walkWeight = 0f;
                runWeight = 1f;
            }
            float distance = walkWeight * walkSeconds * WalkNaturalMps
                + runWeight * runSeconds * RunNaturalMps;
            if (distance <= 0f) return 1f;
            return Math.Max(PhaseRateMin, Math.Min(PhaseRateMax, speed / distance));
        }
    }
}
