using System;
using LiteCodec.Snapshot;
using LiteProtocol;
using LiteSim.Determinism;
using LiteSim.Pipeline;
using LiteSim.World;
using LiteSim.World.Aoi;
using Server.Features.Room.Kernel;

namespace Server.Features.Room.Hosting
{
    /// <summary>
    /// 快照广播管线：30Hz 抽帧编排 / Ack-Baseline 字段级二进制差分 / AOI 可见裁剪 / 背压降级。
    /// </summary>
    public sealed class SnapshotPipeline
    {
        private readonly IBroadcastSeat[] _seats;
        private readonly BinarySnapshotEncoder _encoder;
        private readonly ClientVisibilityHistory[] _visibilities;
        private readonly AoiConfig _aoi;
        private readonly int _snapshotHz;
        private Action<IBroadcastSeat, ArraySegment<byte>, DeliveryChannel> _sendTo;
        private int _broadcastOrdinal;
        private bool _forceFullPending;

        // ---- Ops 计数（广播面）----
        public long SnapshotSent;
        public long SnapshotFullSent;
        public long BackpressureThrottled;
        public long SnapshotDropped;
        public int LastSnapshotBytes;
        public int LastSnapshotWireBytes;

        /// <summary>编码器只读暴露（Ops 快照尺寸与增量槽位统计用）。</summary>
        public BinarySnapshotEncoder Encoder => _encoder;

        public SnapshotPipeline(IBroadcastSeat[] seats, BinarySnapshotEncoder encoder = null, AoiConfig aoi = null,
            int snapshotHz = ProtocolConstants.DefaultSnapshotHz,
            Action<IBroadcastSeat, ArraySegment<byte>, DeliveryChannel> sendTo = null)
        {
            if (snapshotHz < ProtocolConstants.MinSnapshotHz || snapshotHz > ProtocolConstants.MaxSnapshotHz)
                throw new ArgumentOutOfRangeException(nameof(snapshotHz), snapshotHz,
                    $"快照频率越界（允许 {ProtocolConstants.MinSnapshotHz}..{ProtocolConstants.MaxSnapshotHz}）");

            _seats = seats;
            _aoi = aoi ?? AoiConfig.Default;
            _snapshotHz = snapshotHz;
            _encoder = encoder ?? new BinarySnapshotEncoder(_aoi);
            _sendTo = sendTo;
            _visibilities = new ClientVisibilityHistory[seats?.Length ?? 0];
            for (int i = 0; i < _visibilities.Length; i++)
                _visibilities[i] = new ClientVisibilityHistory();
        }

        /// <summary>绑定预编码二进制快照发送出口（已含 1B PacketType.StateSnapshot 信封头）。</summary>
        public void BindSender(Action<IBroadcastSeat, ArraySegment<byte>, DeliveryChannel> sendTo) => _sendTo = sendTo;

        public void RequestFullSnapshot() => _forceFullPending = true;

        /// <summary>按节拍向可播席位发送状态快照；若本帧执行了广播返回 <c>true</c>。</summary>
        public bool BroadcastIfDue(int frame, WorldState authSim, InputGate gate, Func<int, long> entityIdOf,
            Func<int, bool> seatBroadcastable = null)
        {
            if (frame <= 0) return false;
            int stride = SimConstants.TickRate / _snapshotHz;
            if (stride < 1) stride = 1;
            _broadcastOrdinal++;
            if (_broadcastOrdinal % stride != 0) return false;

            int broadcastIndex = _broadcastOrdinal / stride;
            bool Suppressed(int p) => seatBroadcastable != null && !seatBroadcastable(p);

            bool roomForceFull = _forceFullPending;
            _forceFullPending = false;
            _encoder.BeginFrame(frame, in authSim);

            for (int p = 0; p < _seats.Length; p++)
            {
                IBroadcastSeat seat = _seats[p];
                if (seat == null || seat.Disconnected || Suppressed(p)) continue;

                UpdateBackpressureTier(seat.Account, frame);
                if (seat.Account.BackpressureTier >= 1 && broadcastIndex % ProtocolConstants.ThrottledStride != 0)
                {
                    BackpressureThrottled++;
                    continue;
                }

                bool seatFull = roomForceFull || _encoder.NeedsFull(seat.Account.LastAckSnapshot);
                SendSnapshot(seat, p, frame, authSim, gate, entityIdOf, seatFull);
            }
            return true;
        }

        private void SendSnapshot(IBroadcastSeat seat, int playerId, int frame, WorldState authSim, InputGate gate,
            Func<int, long> entityIdOf, bool forceFull)
        {
            BroadcastAccount account = seat.Account;
            long entityId = entityIdOf(playerId);
            SimVector3 viewPos = ResolvePosition(authSim, entityId);
            float radius = account.BackpressureTier >= 2 ? _aoi.ThrottleRadius : _aoi.Radius;
            int ackInput = Math.Min(gate.LastAcceptedFrame(playerId), frame);
            ClientVisibilityHistory vis = playerId >= 0 && playerId < _visibilities.Length ? _visibilities[playerId] : null;
            bool trim = account.BackpressureTier >= 3;

            ArraySegment<byte> packet = _encoder.EncodeForClient(
                frame, authSim, ackInput, account.LastAckSnapshot, viewPos, radius, entityId, vis,
                forceFull: forceFull, trimFarthest: trim);

            int payloadBytes = Math.Max(0, packet.Count - WireBudget.TypeBytes);
            LastSnapshotBytes = payloadBytes;
            LastSnapshotWireBytes = packet.Count + WireBudget.EnvelopeBytes;

            if (WireBudget.RequiresFallback(payloadBytes) && !forceFull && !trim)
            {
                packet = _encoder.EncodeForClient(
                    frame, authSim, ackInput, account.LastAckSnapshot, viewPos, radius, entityId, vis,
                    forceFull: false, trimFarthest: true);
                payloadBytes = Math.Max(0, packet.Count - WireBudget.TypeBytes);
                LastSnapshotBytes = payloadBytes;
                LastSnapshotWireBytes = packet.Count + WireBudget.EnvelopeBytes;
            }

            if (WireBudget.RequiresFallback(payloadBytes))
            {
                SnapshotDropped++;
                return;
            }

            if (BinarySnapshotDecoder.TryPeekHeader(packet, out var hdr) && hdr.IsFull)
                SnapshotFullSent++;

            account.RecordSnapshotSend(frame, payloadBytes);
            SnapshotSent++;
            _sendTo?.Invoke(seat, packet, DeliveryChannel.Unreliable);
        }

        private static void UpdateBackpressureTier(BroadcastAccount account, int frame)
        {
            long queued = account.SendQueueBytes - account.AckedBytes;
            if (queued < 0) queued = 0;

            if (queued > ProtocolConstants.BackpressureQueueLimitBytes)
            {
                account.RaiseBackpressureTier();
                return;
            }

            if (account.BackpressureTier > 0)
            {
                if (queued <= ProtocolConstants.BackpressureQueueLimitBytes * ProtocolConstants.BackpressureRecoverRatio)
                {
                    if (account.RecoverSinceFrame < 0) account.MarkRecoverObservation(frame);
                    else if (frame - account.RecoverSinceFrame >= ProtocolConstants.RecoverHoldMillis * SimConstants.TickRate / 1000)
                        account.LowerBackpressureTier();
                }
                else
                {
                    account.ClearRecoverObservation();
                }
            }
        }

        private static SimVector3 ResolvePosition(WorldState authSim, long entityId)
        {
            if (authSim.TryResolve(entityId, out int slot)) return authSim.Entities[slot].Pos;
            return SimVector3.Zero;
        }
    }
}
