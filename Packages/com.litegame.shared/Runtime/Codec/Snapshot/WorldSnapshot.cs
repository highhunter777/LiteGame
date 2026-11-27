using LiteSim.Pipeline;
using LiteSim.World;

namespace LiteCodec.Snapshot
{
    /// <summary>帧级快照摘要：帧号 + RngState + 活体位图 + 定长槽位表。</summary>
    public sealed class WorldSnapshot
    {
        public int Frame;
        public ulong RngState;
        public readonly uint[] AliveBitmap = new uint[(SimConstants.MaxEntities + 31) / 32];
        public readonly EntitySnapshot[] Entities = new EntitySnapshot[SimConstants.MaxEntities];
        public int AliveCount;

        public void Capture(in WorldState s)
        {
            Frame = s.Frame;
            RngState = s.RngState;
            System.Array.Copy(s.AliveBitmap, AliveBitmap, AliveBitmap.Length);
            AliveCount = s.AliveCount();
        }

        public void CaptureFull(in WorldState s)
        {
            Capture(s);
            for (int i = 0; i < SimConstants.MaxEntities; i++)
            {
                if (!s.IsAlive(i)) continue;
                Entities[i] = EntitySnapshot.Capture(in s, i);
            }
        }

        public bool Matches(int slot, in WorldState s)
        {
            return EntitySnapshot.BitEqual(Entities[slot], EntitySnapshot.Capture(in s, slot));
        }

        public static EntitySnapshot Capture(in WorldState s, int slot)
            => EntitySnapshot.Capture(in s, slot);
    }
}
