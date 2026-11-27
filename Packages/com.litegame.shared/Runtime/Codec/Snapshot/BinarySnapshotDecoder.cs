using System;
using LiteCodec.Binary;
using LiteProtocol;
using LiteSim.Pipeline;
using LiteSim.World;

namespace LiteCodec.Snapshot
{
    /// <summary>
    /// 热路径二进制字段级差分快照解码器（客户端侧，运行期零堆分配）。
    /// 维护对称 32 帧摘要环，按 <c>BaseFrame + FieldMask</c> 原地重建世界镜像并提取逐槽和解校验材料。
    /// </summary>
    public sealed class BinarySnapshotDecoder
    {
        private readonly SnapshotBaselineRing _ring;

        public BinarySnapshotDecoder(int historyDepth = SnapshotBaselineRing.DefaultCapacity)
        {
            _ring = new SnapshotBaselineRing(historyDepth);
        }

        public void Reset() => _ring.Clear();

        /// <summary>快速只读解析 22B 二进制快照包头（供入站单调帧号守卫与 AckInput 读取，零分配）。</summary>
        public static bool TryPeekHeader(ArraySegment<byte> packet, out BinarySnapshotHeader header)
        {
            header = default;
            if (packet.Array == null || packet.Count < 22) return false;
            var r = new BinaryBufferReader(packet);
            if (!r.TryReadByte(out byte pktType) || pktType != (byte)PacketType.StateSnapshot) return false;
            if (!r.TryReadByte(out byte flags)) return false;
            if (!r.TryReadInt32(out int frame)) return false;
            if (!r.TryReadInt32(out int baseFrame)) return false;
            if (!r.TryReadInt32(out int ackInput)) return false;
            if (!r.TryReadUInt32(out uint checksum)) return false;
            if (!r.TryReadUInt32(out uint matchChecksum)) return false;
            header = new BinarySnapshotHeader
            {
                IsFull = (flags & BinarySnapshotEncoder.FlagIsFull) != 0,
                HasMatchDelta = (flags & BinarySnapshotEncoder.FlagHasMatchDelta) != 0,
                HasPrivateState = (flags & BinarySnapshotEncoder.FlagHasPrivateState) != 0,
                Frame = frame,
                BaseFrame = baseFrame,
                AckInput = ackInput,
                Checksum = checksum,
                MatchChecksum = matchChecksum,
            };
            return true;
        }

        /// <summary>
        /// 解码一份紧凑二进制快照并直接套用到持久镜像 <paramref name="dstMirror"/>。
        /// 若包格式损坏、截断或增量基线已丢失，返回 false（调用方保持旧 ack 水位触发服务端全量兜底）。
        /// </summary>
        public bool TryDecodeAndApply(
            ArraySegment<byte> packet,
            WorldState dstMirror,
            out BinarySnapshotHeader header,
            int[] slotBuf,
            uint[] slotChecksumBuf,
            out int slotCount)
        {
            header = default;
            slotCount = 0;
            if (dstMirror == null || packet.Array == null || packet.Count < 22) return false;

            var r = new BinaryBufferReader(packet);
            if (!r.TryReadByte(out byte pktType) || pktType != (byte)PacketType.StateSnapshot) return false;
            if (!r.TryReadByte(out byte flags)) return false;
            if (!r.TryReadInt32(out int frame)) return false;
            if (!r.TryReadInt32(out int baseFrame)) return false;
            if (!r.TryReadInt32(out int ackInput)) return false;
            if (!r.TryReadUInt32(out uint checksum)) return false;
            if (!r.TryReadUInt32(out uint matchChecksum)) return false;

            bool isFull = (flags & BinarySnapshotEncoder.FlagIsFull) != 0;
            bool hasMatch = (flags & BinarySnapshotEncoder.FlagHasMatchDelta) != 0;
            bool hasPrivate = (flags & BinarySnapshotEncoder.FlagHasPrivateState) != 0;

            SnapshotBaselineRing.Entry baseline = null;
            if (!isFull)
            {
                if (baseFrame <= 0 || !_ring.TryGet(baseFrame, out baseline))
                    return false;
            }

            if (isFull)
            {
                dstMirror.ClearAllTables();
            }
            else
            {
                // 从基线恢复 Match 底稿，再套用增量 Match 字段
                dstMirror.Match = baseline.Match;
            }

            if (hasMatch)
            {
                if (!BinarySnapshotCodec.TryReadMatchDelta(ref r, ref dstMirror.Match))
                    return false;
            }

            if (!r.TryReadUInt16(out ushort rawCount) || rawCount > SimConstants.MaxEntities)
                return false;

            int highest = -1;
            for (int i = 0; i < rawCount; i++)
            {
                // 先预读槽位（通过 Copy 基线或默认底稿），再原地应用 FieldMask
                // 这里直接读槽位并按需初始化底稿
                if (r.Remaining < 10) return false;
                // 预 peek slot（2B）以便从 baseline 取底稿
                int slotPeek = packet.Array[packet.Offset + (packet.Count - r.Remaining)]
                             | (packet.Array[packet.Offset + (packet.Count - r.Remaining) + 1] << 8);
                if (slotPeek < 0 || slotPeek >= SimConstants.MaxEntities) return false;

                EntitySnapshot work = (!isFull && baseline.IsAlive(slotPeek))
                    ? baseline.Entities[slotPeek]
                    : default;

                if (!BinarySnapshotCodec.TryReadEntityDelta(ref r, out int slot, out _, out uint slotChecksum, ref work))
                    return false;
                if (slot < 0 || slot >= SimConstants.MaxEntities) return false;

                BinarySnapshotCodec.ApplyEntitySnapshotToWorld(in work, dstMirror, slot);
                dstMirror.AliveBitmap[slot >> 5] |= 1u << (slot & 31);
                if (slot > highest) highest = slot;

                if (slotBuf != null && slotChecksumBuf != null && slotCount < slotBuf.Length && slotCount < slotChecksumBuf.Length)
                {
                    slotBuf[slotCount] = slot;
                    slotChecksumBuf[slotCount] = slotChecksum;
                    slotCount++;
                }
            }

            dstMirror.Frame = frame;
            dstMirror.SetAllocatorIdleSlot(highest + 1);

            if (hasPrivate)
            {
                if (!BinarySnapshotCodec.TryReadPrivateState(ref r, dstMirror))
                    return false;
            }

            // 将重建后的完整公开摘要写入本地基线环，供后续增量帧作为 BaseFrame
            _ring.RecordFromWorld(frame, in dstMirror);

            header = new BinarySnapshotHeader
            {
                IsFull = isFull,
                HasMatchDelta = hasMatch,
                HasPrivateState = hasPrivate,
                Frame = frame,
                BaseFrame = baseFrame,
                AckInput = ackInput,
                Checksum = checksum,
                MatchChecksum = matchChecksum,
            };
            return true;
        }
    }
}
