using System;
using LiteSim.Determinism;

namespace LiteSim.Combat.Config
{
    /// <summary>受击部位分类（数值越小优先级越高：同距交点按 Head > Torso > Limb 裁定）。</summary>
    public enum HitboxZone : byte
    {
        Head = 0,
        Torso = 1,
        Limb = 2,
    }

    /// <summary>
    /// 角色局部空间单颗受击胶囊（坐标系：X=右、Y=上、Z=前，与角色 prefab 及 MuzzleOffset 同口径）。
    /// </summary>
    public readonly struct HitboxCapsule
    {
        public readonly string Name;
        public readonly HitboxZone Zone;
        public readonly SimVector3 LocalA;
        public readonly SimVector3 LocalB;
        public readonly float Radius;

        public HitboxCapsule(string name, HitboxZone zone, SimVector3 localA, SimVector3 localB, float radius)
        {
            Name = name ?? string.Empty;
            Zone = zone;
            LocalA = localA;
            LocalB = localB;
            Radius = radius;
        }
    }

    /// <summary>
    /// 确定性人形多胶囊受击盒配置（不可变，双端同源投影自 <c>Combat/tbhitbox.bytes</c>）。
    /// 附带由全部胶囊派生的外包圆柱尺寸（供 <c>SimRaycast</c> Broad-Phase 粗筛，保证绝不漏检伸出肢体）。
    /// </summary>
    public sealed class HumanoidHitboxProfile
    {
        private readonly HitboxCapsule[] _capsules;

        public int Count => _capsules.Length;
        public float OuterRadius { get; }
        public float OuterHeight { get; }

        public ref readonly HitboxCapsule this[int index] => ref _capsules[index];

        /// <summary>导出值类型数组副本（供 <see cref="LiteSim.World.WorldState"/> 无引用字段布局契约持有）。</summary>
        public HitboxCapsule[] CopyCapsules()
        {
            var copy = new HitboxCapsule[_capsules.Length];
            Array.Copy(_capsules, copy, _capsules.Length);
            return copy;
        }

        public HumanoidHitboxProfile(HitboxCapsule[] capsules)
        {
            if (capsules == null || capsules.Length == 0)
                throw new ArgumentException("人形受击盒至少需要 1 颗胶囊", nameof(capsules));

            _capsules = new HitboxCapsule[capsules.Length];
            float maxR = 0f;
            float maxH = 0f;
            for (int i = 0; i < capsules.Length; i++)
            {
                HitboxCapsule c = capsules[i];
                _capsules[i] = c;
                float rA = SimMath.Sqrt(SimMath.MulAdd2(c.LocalA.X, c.LocalA.X, c.LocalA.Z, c.LocalA.Z)) + c.Radius;
                float rB = SimMath.Sqrt(SimMath.MulAdd2(c.LocalB.X, c.LocalB.X, c.LocalB.Z, c.LocalB.Z)) + c.Radius;
                if (rA > maxR) maxR = rA;
                if (rB > maxR) maxR = rB;
                float hA = c.LocalA.Y + c.Radius;
                float hB = c.LocalB.Y + c.Radius;
                if (hA > maxH) maxH = hA;
                if (hB > maxH) maxH = hB;
            }

            OuterRadius = maxR;
            OuterHeight = maxH;
        }

        /// <summary>默认 11 胶囊人形受击盒（与 <c>Luban/Data/hitbox.xlsx</c> 初值同源，大腿/小腿与上臂/前臂分段贴合屈膝举枪姿态）。</summary>
        public static HumanoidHitboxProfile Default { get; } = new HumanoidHitboxProfile(new[]
        {
            new HitboxCapsule("Head",          HitboxZone.Head,  new SimVector3( 0.018f, 1.355f,  0.044f), new SimVector3( 0.018f, 1.485f,  0.044f), 0.120f),
            new HitboxCapsule("UpperTorso",    HitboxZone.Torso, new SimVector3(-0.013f, 1.015f, -0.045f), new SimVector3(-0.018f, 1.277f, -0.001f), 0.145f),
            new HitboxCapsule("LowerTorso",    HitboxZone.Torso, new SimVector3( 0.000f, 0.867f, -0.001f), new SimVector3(-0.013f, 1.015f, -0.045f), 0.140f),
            new HitboxCapsule("LeftUpperArm",  HitboxZone.Limb,  new SimVector3(-0.116f, 1.219f,  0.072f), new SimVector3(-0.067f, 1.131f,  0.273f), 0.065f),
            new HitboxCapsule("LeftForearm",   HitboxZone.Limb,  new SimVector3(-0.067f, 1.131f,  0.273f), new SimVector3( 0.034f, 1.254f,  0.451f), 0.060f),
            new HitboxCapsule("RightUpperArm", HitboxZone.Limb,  new SimVector3( 0.072f, 1.265f, -0.097f), new SimVector3( 0.212f, 1.097f, -0.046f), 0.065f),
            new HitboxCapsule("RightForearm",  HitboxZone.Limb,  new SimVector3( 0.212f, 1.097f, -0.046f), new SimVector3( 0.096f, 1.220f,  0.122f), 0.060f),
            new HitboxCapsule("LeftThigh",     HitboxZone.Limb,  new SimVector3(-0.056f, 0.879f,  0.052f), new SimVector3(-0.062f, 0.480f,  0.258f), 0.098f),
            new HitboxCapsule("LeftCalf",      HitboxZone.Limb,  new SimVector3(-0.062f, 0.480f,  0.258f), new SimVector3(-0.249f, 0.105f,  0.150f), 0.078f),
            new HitboxCapsule("RightThigh",    HitboxZone.Limb,  new SimVector3( 0.057f, 0.855f, -0.054f), new SimVector3( 0.248f, 0.452f, -0.004f), 0.098f),
            new HitboxCapsule("RightCalf",     HitboxZone.Limb,  new SimVector3( 0.248f, 0.452f, -0.004f), new SimVector3( 0.256f, 0.110f, -0.270f), 0.078f),
        });
    }
}
