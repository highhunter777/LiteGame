using System;
using System.Collections.Generic;

namespace LiteGame.Dev.WeakNet.Profile
{
    /// <summary>弱网注入参数快照（开发面专用；release 不编译）。</summary>
    public readonly struct WeakNetProfile
    {
        public readonly bool Enabled;
        public readonly int LatencyMs;
        public readonly int JitterMs;
        public readonly int LossPermille;
        public readonly int DuplicatePermille;
        public readonly int ReorderPermille;
        public readonly uint Seed;

        public WeakNetProfile(bool enabled, int latencyMs, int jitterMs, int lossPermille,
            int duplicatePermille, int reorderPermille, uint seed)
        {
            Enabled = enabled;
            LatencyMs = latencyMs;
            JitterMs = jitterMs;
            LossPermille = lossPermille;
            DuplicatePermille = duplicatePermille;
            ReorderPermille = reorderPermille;
            Seed = seed;
        }

        public static readonly WeakNetProfile None = new WeakNetProfile(false, 0, 0, 0, 0, 0, 0);

        public bool IsValid =>
            LatencyMs >= 0 && JitterMs >= 0 &&
            LossPermille >= 0 && LossPermille <= 1000 &&
            DuplicatePermille >= 0 && DuplicatePermille <= 1000 &&
            ReorderPermille >= 0 && ReorderPermille <= 1000;
    }

    /// <summary>只读弱网预设表（关闭 / 局域网 / 移动 / 高丢包）。</summary>
    public static class WeakNetPresets
    {
        public readonly struct Info
        {
            public readonly string Name;
            public readonly WeakNetProfile Profile;

            public Info(string name, WeakNetProfile profile)
            {
                Name = name;
                Profile = profile;
            }
        }

        public static readonly IReadOnlyList<Info> All = Array.AsReadOnly(new[]
        {
            new Info("none", WeakNetProfile.None),
            new Info("lan", new WeakNetProfile(true, 5, 0, 0, 0, 0, 1)),
            new Info("mobile", new WeakNetProfile(true, 80, 20, 50, 10, 20, 7)),
            new Info("lossy", new WeakNetProfile(true, 150, 40, 100, 20, 50, 11)),
        });

        public static bool TryGet(string name, out WeakNetProfile profile)
        {
            for (int i = 0; i < All.Count; i++)
            {
                if (All[i].Name == name)
                {
                    profile = All[i].Profile;
                    return true;
                }
            }
            profile = WeakNetProfile.None;
            return false;
        }

        public static string NameOf(WeakNetProfile profile)
        {
            for (int i = 0; i < All.Count; i++)
            {
                if (All[i].Profile.Equals(profile)) return All[i].Name;
            }
            return "custom";
        }
    }

    /// <summary>确定性随机源：固定种子下决策序列可复现（上下行各持一实例）。</summary>
    public sealed class WeakNetRandom
    {
        private uint _state;

        public WeakNetRandom(uint seed)
        {
            Seed = seed == 0 ? 0x9E3779B9u : seed;
            _state = Seed;
        }

        public uint Seed { get; }

        public uint NextUInt()
        {
            uint x = _state;
            x ^= x << 13;
            x ^= x >> 17;
            x ^= x << 5;
            _state = x;
            return x;
        }

        public int NextRange(int minInclusive, int maxExclusive)
        {
            if (maxExclusive <= minInclusive) return minInclusive;
            return minInclusive + (int)(NextUInt() % (uint)(maxExclusive - minInclusive));
        }
    }
}
