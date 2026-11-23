using System.Text;
using LiteGame.Dev.WeakNet.Profile;

namespace LiteGame.Dev.WeakNet.Stats
{
    /// <summary>弱网注入只读快照（HUD/测试共用；不参与判定）。</summary>
    public readonly struct WeakNetSnapshot
    {
        public readonly bool Enabled;
        public readonly string Preset;
        public readonly WeakNetProfile Profile;
        public readonly WeakNetStats Stats;

        public WeakNetSnapshot(bool enabled, string preset, WeakNetProfile profile, WeakNetStats stats)
        {
            Enabled = enabled;
            Preset = preset ?? "none";
            Profile = profile;
            Stats = stats;
        }

        public void AppendLines(StringBuilder sb)
        {
            if (!Enabled) return;
            sb.Append("注入: ").Append(Preset)
              .Append(' ').Append(Profile.LatencyMs).Append('±').Append(Profile.JitterMs).Append("ms")
              .Append(" 丢").Append(Profile.LossPermille / 10.0).Append('%')
              .Append(" 重").Append(Profile.DuplicatePermille / 10.0).Append('%')
              .Append(" 乱").Append(Profile.ReorderPermille / 10.0).Append('%')
              .Append(" seed=").Append(Stats.Seed)
              .Append(" | 队列").Append(Stats.Queued)
              .Append(" 丢").Append(Stats.Dropped)
              .Append(" 重").Append(Stats.Duplicated)
              .Append(" 乱").Append(Stats.Reordered)
              .Append(" 溢").Append(Stats.Overflow);
        }
    }

    /// <summary>注入统计只读快照（HUD/测试共用；不参与判定）。</summary>
    public readonly struct WeakNetStats
    {
        public readonly uint Seed;
        public readonly int RollCount;
        public readonly int Queued;
        public readonly int Dropped;
        public readonly int DroppedUp;
        public readonly int DroppedDown;
        public readonly int Duplicated;
        public readonly int Reordered;
        public readonly int Overflow;
        public readonly int Released;

        public WeakNetStats(uint seed, int rollCount, int queued, int dropped, int droppedUp, int droppedDown,
            int duplicated, int reordered, int overflow, int released)
        {
            Seed = seed;
            RollCount = rollCount;
            Queued = queued;
            Dropped = dropped;
            DroppedUp = droppedUp;
            DroppedDown = droppedDown;
            Duplicated = duplicated;
            Reordered = reordered;
            Overflow = overflow;
            Released = released;
        }

        public static readonly WeakNetStats Empty = new WeakNetStats(0, 0, 0, 0, 0, 0, 0, 0, 0, 0);
    }
}
