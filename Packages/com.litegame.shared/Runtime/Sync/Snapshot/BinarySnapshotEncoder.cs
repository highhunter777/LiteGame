using LiteMath;
using System;
using System.Collections.Generic;
using LiteSync.Binary;
using LiteProtocol;
using LiteSim.Determinism;
using LiteSim.Pipeline;
using LiteSim.World;
using LiteSync.Aoi;

namespace LiteSync.Snapshot
{
    /// <summary>二进制快照包头摘要（编解码共用）。</summary>
    public struct BinarySnapshotHeader
    {
        public bool IsFull;
        public bool HasMatchDelta;
        public bool HasPrivateState;
        public int Frame;
        public int BaseFrame;
        public int AckInput;
        public uint Checksum;
        public uint MatchChecksum;
    }

    /// <summary>
    /// 热路径二进制字段级差分编码器（Ack-Baseline + 每客户端可见位图 + 紧凑二进制流）。
    /// 每广播帧调一次 <see cref="BeginFrame"/>，再为每个席位调 <see cref="EncodeForClient"/>。
    /// </summary>
    public sealed class BinarySnapshotEncoder
    {
        public const byte FlagIsFull = 1 << 0;
        public const byte FlagHasMatchDelta = 1 << 1;
        public const byte FlagHasPrivateState = 1 << 2;

        private readonly SnapshotBaselineRing _ring;
        private readonly AoiFilter _aoi;
        private readonly BinaryBufferWriter _writer = new BinaryBufferWriter(1024);
        private readonly List<int> _visible = new List<int>(SimConstants.MaxEntities);
        private readonly int[] _emitSlots = new int[SimConstants.MaxEntities];
        private readonly uint[] _emitMasks = new uint[SimConstants.MaxEntities];
        private readonly uint[] _nextKnownBitmap = new uint[(SimConstants.MaxEntities + 31) / 32];

        private SnapshotBaselineRing.Entry _current;
        private int _lastBroadcastFrame = -1;
        private int _lastFullFrame = int.MinValue;

        public int LastEncodedBytes { get; private set; }
        public int LastSlotCount { get; private set; }
        public int LastDeltaCount => LastSlotCount;
        public int LastBroadcastFrame => _lastBroadcastFrame;
        public int FramesSinceFull => _lastFullFrame == int.MinValue ? int.MaxValue : _lastBroadcastFrame - _lastFullFrame;

        public bool NeedsFull(int clientAckSnapshot)
            => FramesSinceFull >= ProtocolConstants.FullEveryFrames
            || clientAckSnapshot < _lastBroadcastFrame - ProtocolConstants.FullResendAckLagFrames;

        /// <summary>一次性编码全量二进制快照并拷贝为独立字节数组（供 ReconnectResponse 与本地回环使用）。</summary>
        public static byte[] EncodeFullCopy(int frame, WorldState state, int ackInput, long viewerEntityId)
        {
            var enc = new BinarySnapshotEncoder(AoiConfig.Default, historyDepth: 2);
            enc.BeginFrame(frame, in state);
            var seg = enc.EncodeForClient(frame, state, ackInput, 0, SimVector3.Zero, 0f, viewerEntityId, null, forceFull: true);
            var copy = new byte[seg.Count];
            Buffer.BlockCopy(seg.Array, seg.Offset, copy, 0, seg.Count);
            return copy;
        }

        public BinarySnapshotEncoder(AoiConfig aoi = null, int historyDepth = SnapshotBaselineRing.DefaultCapacity)
        {
            _ring = new SnapshotBaselineRing(historyDepth);
            _aoi = new AoiFilter(aoi ?? AoiConfig.Default);
        }

        public void Reset()
        {
            _ring.Clear();
            _current = null;
        }

        /// <summary>每广播帧调用一次：采集权威公开摘要进 32 帧基线环。</summary>
        public void BeginFrame(int frame, in WorldState state)
        {
            _current = _ring.RecordFromWorld(frame, in state);
            _lastBroadcastFrame = frame;
        }

        /// <summary>
        /// 为单个客户端编码紧凑二进制快照（含 1B PacketType.StateSnapshot 信封头）。
        /// 返回的 <see cref="ArraySegment{T}"/> 在下次调用前有效（零堆分配）。
        /// </summary>
        public ArraySegment<byte> EncodeForClient(
            int frame,
            WorldState state,
            int ackInput,
            int clientAckSnapshotFrame,
            SimVector3 viewPos,
            float aoiRadius,
            long viewerEntityId,
            ClientVisibilityHistory clientVisibility,
            bool forceFull = false,
            bool trimFarthest = false)
        {
            if (_current == null || _current.Frame != frame)
                BeginFrame(frame, in state);

            SnapshotBaselineRing.Entry baseline = null;
            uint[] baseKnown = null;
            bool hasBase = !forceFull
                && clientAckSnapshotFrame > 0
                && clientAckSnapshotFrame < frame
                && _ring.TryGet(clientAckSnapshotFrame, out baseline)
                && clientVisibility != null
                && clientVisibility.TryGetKnownBitmap(clientAckSnapshotFrame, out baseKnown);

            bool isFull = !hasBase;
            if (!isFull && !AliveBitmapEqual(baseline.AliveBitmap, state.AliveBitmap))
                isFull = true;

            _writer.Reset();
            _writer.WriteByte((byte)PacketType.StateSnapshot);

            uint matchMask = isFull
                ? BinarySnapshotCodec.AllMatchFieldsMask
                : BinarySnapshotCodec.ComputeMatchFieldMask(in baseline.Match, in state.Match);
            bool hasMatch = matchMask != 0u;
            bool hasPrivate = viewerEntityId != 0L && state.TryResolve(viewerEntityId, out _);

            byte flags = 0;
            if (isFull) flags |= FlagIsFull;
            if (hasMatch) flags |= FlagHasMatchDelta;
            if (hasPrivate) flags |= FlagHasPrivateState;

            int emitCount = 0;
            Array.Clear(_nextKnownBitmap, 0, _nextKnownBitmap.Length);

            if (isFull)
            {
                _lastFullFrame = frame;
                Array.Copy(state.AliveBitmap, _nextKnownBitmap, _nextKnownBitmap.Length);
                for (int i = 0; i < SimConstants.MaxEntities; i++)
                {
                    if (!state.IsAlive(i)) continue;
                    _emitSlots[emitCount] = i;
                    _emitMasks[emitCount] = EntitySnapshot.AllFieldsMask;
                    emitCount++;
                }
            }
            else
            {
                Array.Copy(baseKnown, _nextKnownBitmap, _nextKnownBitmap.Length);
                _visible.Clear();
                _aoi.CollectVisible(in state, viewPos, aoiRadius, _visible);

                for (int v = 0; v < _visible.Count; v++)
                {
                    int slot = _visible[v];
                    if (!state.IsAlive(slot)) continue;
                    bool knownInBase = (baseKnown[slot >> 5] & (1u << (slot & 31))) != 0u;
                    uint fieldMask = knownInBase
                        ? EntitySnapshot.ComputeFieldMask(in baseline.Entities[slot], in _current.Entities[slot])
                        : EntitySnapshot.AllFieldsMask;
                    if (fieldMask == 0u) continue;

                    _emitSlots[emitCount] = slot;
                    _emitMasks[emitCount] = fieldMask;
                    emitCount++;
                    _nextKnownBitmap[slot >> 5] |= 1u << (slot & 31);
                }

                if (trimFarthest && emitCount > 1)
                {
                    int keep = Math.Max(1, (int)(emitCount * ProtocolConstants.ThrottleEntityKeepRatio));
                    if (keep < emitCount)
                    {
                        // 简单稳定按距离裁剪：保留距 viewPos 最近的 keep 个，再恢复槽位升序（ComputeVisibleChecksum 要求升序）
                        TrimEmitSlotsByDistance(in state, viewPos, ref emitCount, keep);
                    }
                }
            }

            uint checksum = isFull
                ? SimChecksum.ComputePublicChecksum(state)
                : SimChecksum.ComputeVisibleChecksum(in state, _emitSlots, emitCount);
            uint matchChecksum = SimChecksum.ComputeMatchChecksum(in state.Match);

            _writer.WriteByte(flags);
            _writer.WriteInt32(frame);
            _writer.WriteInt32(isFull ? 0 : clientAckSnapshotFrame);
            _writer.WriteInt32(ackInput);
            _writer.WriteUInt32(checksum);
            _writer.WriteUInt32(matchChecksum);

            if (hasMatch)
                BinarySnapshotCodec.WriteMatchDelta(_writer, matchMask, in state.Match);

            _writer.WriteUInt16((ushort)emitCount);
            for (int k = 0; k < emitCount; k++)
            {
                int slot = _emitSlots[k];
                uint slotChecksum = SimChecksum.ComputeEntityPublicChecksum(
                    in state.Entities[slot], in state.Actions[slot * SimConstants.ActionSlotsPerEntity]);
                BinarySnapshotCodec.WriteEntityDelta(_writer, slot, _emitMasks[k], slotChecksum, in _current.Entities[slot]);
            }

            if (hasPrivate)
                BinarySnapshotCodec.WritePrivateState(_writer, state, viewerEntityId);

            clientVisibility?.RecordFrame(frame, _nextKnownBitmap);
            LastSlotCount = emitCount;
            LastEncodedBytes = _writer.Length;
            return _writer.AsSegment();
        }

        private void TrimEmitSlotsByDistance(in WorldState state, SimVector3 viewPos, ref int count, int keep)
        {
            // 就地选择距 viewPos 最近的 keep 个槽位，再按槽位升序排列（零分配）
            for (int i = 0; i < keep; i++)
            {
                int best = i;
                float bestD2 = DistSq(in state.Entities[_emitSlots[i]].Pos, viewPos);
                for (int j = i + 1; j < count; j++)
                {
                    float d2 = DistSq(in state.Entities[_emitSlots[j]].Pos, viewPos);
                    if (d2 < bestD2) { bestD2 = d2; best = j; }
                }
                if (best != i)
                {
                    int ts = _emitSlots[i]; _emitSlots[i] = _emitSlots[best]; _emitSlots[best] = ts;
                    uint tm = _emitMasks[i]; _emitMasks[i] = _emitMasks[best]; _emitMasks[best] = tm;
                }
            }
            count = keep;
            for (int i = 1; i < count; i++)
            {
                int ks = _emitSlots[i];
                uint km = _emitMasks[i];
                int j = i - 1;
                while (j >= 0 && _emitSlots[j] > ks)
                {
                    _emitSlots[j + 1] = _emitSlots[j];
                    _emitMasks[j + 1] = _emitMasks[j];
                    j--;
                }
                _emitSlots[j + 1] = ks;
                _emitMasks[j + 1] = km;
            }
        }

        private static float DistSq(in SimVector3 p, SimVector3 v)
        {
            float dx = p.X - v.X;
            float dz = p.Z - v.Z;
            return SimMath.MulAdd2(dx, dx, dz, dz);
        }

        private static bool AliveBitmapEqual(uint[] a, uint[] b)
        {
            for (int i = 0; i < a.Length; i++)
                if (a[i] != b[i]) return false;
            return true;
        }
    }
}
