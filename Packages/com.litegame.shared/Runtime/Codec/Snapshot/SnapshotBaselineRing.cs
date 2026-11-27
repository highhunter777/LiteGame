using System;
using LiteSim.Match;
using LiteSim.Pipeline;
using LiteSim.World;

namespace LiteCodec.Snapshot
{
    /// <summary>
    /// 轻量化快照摘要环（默认 32 帧，约 1s @30Hz）：
    /// 服务端供 Ack-Baseline 字段级差分查历史基线帧；客户端供按 BaseFrame 原地重建差分快照。
    /// 构造期一次性分配，运行期零分配。
    /// </summary>
    public sealed class SnapshotBaselineRing
    {
        public const int DefaultCapacity = 32;

        public sealed class Entry
        {
            public int Frame = -1;
            public readonly uint[] AliveBitmap = new uint[(SimConstants.MaxEntities + 31) / 32];
            public readonly EntitySnapshot[] Entities = new EntitySnapshot[SimConstants.MaxEntities];
            public MatchState Match;

            public bool IsAlive(int slot)
                => (AliveBitmap[slot >> 5] & (1u << (slot & 31))) != 0u;
        }

        private readonly Entry[] _entries;

        public int Capacity => _entries.Length;

        public SnapshotBaselineRing(int capacity = DefaultCapacity)
        {
            if (capacity < 2) throw new ArgumentOutOfRangeException(nameof(capacity));
            _entries = new Entry[capacity];
            for (int i = 0; i < capacity; i++) _entries[i] = new Entry();
        }

        public void Clear()
        {
            for (int i = 0; i < _entries.Length; i++)
                _entries[i].Frame = -1;
        }

        /// <summary>采集完整权威世界公开摘要进环（每广播帧调用一次）。</summary>
        public Entry RecordFromWorld(int frame, in WorldState state)
        {
            Entry dst = _entries[SlotOf(frame)];
            dst.Frame = frame;
            dst.Match = state.Match;
            Array.Copy(state.AliveBitmap, dst.AliveBitmap, dst.AliveBitmap.Length);
            for (int i = 0; i < SimConstants.MaxEntities; i++)
            {
                if (state.IsAlive(i))
                    dst.Entities[i] = EntitySnapshot.Capture(in state, i);
                else
                    dst.Entities[i] = default;
            }
            return dst;
        }

        /// <summary>按帧号查找仍在环中的基线快照；若已滑出环或未记录返回 false。</summary>
        public bool TryGet(int frame, out Entry entry)
        {
            if (frame < 0)
            {
                entry = null;
                return false;
            }
            Entry candidate = _entries[SlotOf(frame)];
            if (candidate.Frame == frame)
            {
                entry = candidate;
                return true;
            }
            entry = null;
            return false;
        }

        private int SlotOf(int frame)
        {
            int m = frame % _entries.Length;
            return m < 0 ? m + _entries.Length : m;
        }
    }

    /// <summary>
    /// 每客户端已发送可见位图环（32 帧 × 32B = 1KB/席位）：
    /// 配合 <see cref="SnapshotBaselineRing"/>，精确判定某槽位在客户端已确认的 <c>ackFrame</c> 里是否曾被发送，
    /// 从而在 AOI 新入视野时自动下发全字段初始化（<c>AllFieldsMask</c>），绝不产生残缺槽位。
    /// </summary>
    public sealed class ClientVisibilityHistory
    {
        private readonly int[] _frames;
        private readonly uint[][] _bitmaps;
        private const int WordsPerBitmap = (SimConstants.MaxEntities + 31) / 32;

        public ClientVisibilityHistory(int capacity = SnapshotBaselineRing.DefaultCapacity)
        {
            _frames = new int[capacity];
            _bitmaps = new uint[capacity][];
            for (int i = 0; i < capacity; i++)
            {
                _frames[i] = -1;
                _bitmaps[i] = new uint[WordsPerBitmap];
            }
        }

        public void Clear()
        {
            for (int i = 0; i < _frames.Length; i++) _frames[i] = -1;
        }

        /// <summary>记录本帧发给该客户端后，客户端镜像中已完整初始化的活体槽位集合。</summary>
        public void RecordFrame(int frame, uint[] knownBitmap)
        {
            int idx = SlotOf(frame);
            _frames[idx] = frame;
            Array.Copy(knownBitmap, _bitmaps[idx], WordsPerBitmap);
        }

        public bool TryGetKnownBitmap(int frame, out uint[] bitmap)
        {
            if (frame < 0)
            {
                bitmap = null;
                return false;
            }
            int idx = SlotOf(frame);
            if (_frames[idx] == frame)
            {
                bitmap = _bitmaps[idx];
                return true;
            }
            bitmap = null;
            return false;
        }

        private int SlotOf(int frame)
        {
            int m = frame % _frames.Length;
            return m < 0 ? m + _frames.Length : m;
        }
    }
}
