using System;
using System.Collections.Generic;
using Google.Protobuf;
using LiteNet;
using LiteProtocol;
using LiteSim.Match;
using Server.Apps.GameRoom.Monitor;
using Server.Apps.GameRoom.Rooms.Admission;
using Server.Features.Room.Hosting;
using Server.Features.Room.Kernel;
using Proto = LiteProtocol.Proto;

namespace Server.Apps.GameRoom.Rooms
{
    /// <summary>宿主向 <see cref="RoomWorkerDriver"/> 提供的窄端口。</summary>
    internal interface IRoomWorkerHost
    {
        Server.Features.Diagnostics.RoomDiagnosticsService Diagnostics { get; }
        Ops Ops { get; }
        string BuildHash { get; }
        void NoteWorkerCommand();
        void NoteWorkerPump();
        void NoteMailboxStale();
    }

    /// <summary>房间 Worker 驱动体（从 <c>GameRoomHost</c> 外提）。</summary>
    internal sealed class RoomWorkerDriver
    {
        private readonly IRoomWorkerHost _host;

        public RoomWorkerDriver(IRoomWorkerHost host)
        {
            _host = host ?? throw new ArgumentNullException(nameof(host));
        }

        public void Drive(RoomInstance room)
        {
            _host.NoteWorkerPump();
            room.EnterWorkerDrive();
            room.ClearPumpScheduled();
            try
            {
                DriveCore(room);
            }
            finally
            {
                room.PublishObservation();
                room.CompletePump();
            }
        }

        public void Send(RoomInstance room, IBroadcastSeat seat, PacketType type, IMessage message, DeliveryChannel channel)
            => EnqueueSend(room, seat.ConnectionId, seat.SessionEpoch, type, message, channel == DeliveryChannel.Reliable);

        public void SendRaw(RoomInstance room, IBroadcastSeat seat, ArraySegment<byte> packet, DeliveryChannel channel)
        {
            if (seat.ConnectionId == RoomOutboundEnvelope.NoConnectionId) return;
            var copy = new byte[packet.Count];
            Buffer.BlockCopy(packet.Array, packet.Offset, copy, 0, packet.Count);
            EnqueueOutbound(room, RoomOutboundEnvelope.FromSend(room.RoomId, room.NextOutboundSequence(),
                new RoomSendItem(seat.ConnectionId, seat.SessionEpoch, PacketType.StateSnapshot, copy,
                    channel == DeliveryChannel.Reliable)));
        }

        private void DriveCore(RoomInstance room)
        {
            while (room.PendingControlOutputs == null)
            {
                if (room.Mailbox.TryDequeueControl(out RoomControlEnvelope control))
                {
                    _host.NoteWorkerCommand();
                    ExecuteControl(room, control);
                    continue;
                }
                if (room.Mailbox.TryDequeueInput(out RoomInputEnvelope input))
                {
                    _host.NoteWorkerCommand();
                    if (!room.Runtime.Closed) ExecuteInput(room, input);
                    continue;
                }
                return;
            }
        }

        private void ExecuteControl(RoomInstance room, RoomControlEnvelope envelope)
        {
            RoomCommandKind kind = envelope.Command.Kind;
            if (kind == RoomCommandKind.Tick) room.ClearPendingTick();
            if (room.Runtime.Closed) return;
            if (envelope.RecordSnapshot)
            {
                room.Runtime.RequestRecordSnapshot();
                return;
            }
            RoomCommand command = envelope.Command;
            RoomBroadcastSeat kicked = null;
            if (envelope.OperatorAction is GMAction action)
            {
                switch (action.Kind)
                {
                    case GMActionKind.StartEarly:
                        int owner = room.FindOwner();
                        if (owner < 0) return;
                        command = RoomCommand.StartEarly(owner);
                        break;
                    case GMActionKind.Kick:
                        PlayerSession seat = room.Runtime.SeatOf(action.PlayerId);
                        if (seat == null || seat.Phase == SeatPhase.Disconnected) return;
                        kicked = room.WorkerSeats[action.PlayerId];
                        command = RoomCommand.Disconnect(seat.ConnectionId);
                        break;
                    case GMActionKind.SetRules:
                        room.Runtime.SetTestRules(action.Flags == 0 ? null : MatchTestRules.FromFlags(action.Flags));
                        return;
                    case GMActionKind.Abort:
                        command = RoomCommand.Shutdown(ShutdownReason.Operator);
                        break;
                    default:
                        throw new ArgumentOutOfRangeException(nameof(envelope));
                }
            }
            else if (kind == RoomCommandKind.Tick)
            {
                if (envelope.DrainDeadlineMs >= 0) room.SetDrainDeadline(envelope.DrainDeadlineMs);
                if (room.Draining && envelope.ReceivedAtMs >= room.DrainDeadlineMs)
                {
                    _host.Ops.NoteRoomDrainTimedOut();
                    command = RoomCommand.Shutdown(ShutdownReason.DrainTimeout);
                }
            }

            if (kind == RoomCommandKind.Rebind && envelope.ExpectRebindResponse)
            {
                ExecuteReconnectRebind(room, envelope);
                return;
            }

            int kickConnection = kicked?.ConnectionId ?? RoomOutboundEnvelope.NoConnectionId;
            long kickEpoch = kicked?.SessionEpoch ?? 0;
            IReadOnlyList<RoomOutput> outputs = room.ExecuteCommand(command);
            ApplyControlSideEffects(room, envelope, outputs, command.Kind);
            bool closed = room.Runtime.Closed;
            if (!closed && command.Kind == RoomCommandKind.Tick)
            {
                for (int i = 0; i < outputs.Count; i++)
                    EnqueueOutbound(room, RoomOutboundEnvelope.FromOutput(room.RoomId,
                        room.NextOutboundSequence(), envelope.ConnectionId, envelope.SessionEpoch, outputs[i]));
                Broadcast(room);
                return;
            }

            int extra = kicked != null ? 1 : 0;
            if (outputs.Count == 0 && extra == 0 && !closed) return;
            var batch = BuildOutputBatch(room, envelope.ConnectionId, envelope.SessionEpoch, outputs, extra);
            if (kicked != null) batch[outputs.Count] = Kick(room, kickConnection, kickEpoch);
            if (closed)
            {
                room.PublishTerminalOutputs(batch);
                room.EnqueueTerminalRecord(_host.Diagnostics);
                return;
            }
            if (command.Kind == RoomCommandKind.StartEarly
                && batch.Length <= room.Mailbox.OutboundCapacity - room.Mailbox.OutboundCount)
            {
                foreach (RoomOutboundEnvelope output in batch) EnqueueOutbound(room, output);
                return;
            }
            room.PublishControlOutputs(batch);
        }

        private static RoomOutboundEnvelope Kick(RoomInstance room, int connectionId, long epoch)
            => new RoomOutboundEnvelope(room.RoomId, room.NextOutboundSequence(), connectionId, epoch,
                new RoomDisconnectItem());

        private void ExecuteReconnectRebind(RoomInstance room, RoomControlEnvelope envelope)
        {
            int playerId = envelope.PlayerId;
            PlayerSession seat = room.Runtime.SeatOf(playerId);
            string rejectReason = null;
            if (seat == null) rejectReason = "席位不存在";
            else if (!room.Runtime.Started) rejectReason = "房间不在进行中";

            if (rejectReason != null)
            {
                room.PublishControlOutputs(new[] { BuildSend(room, envelope.ConnectionId, envelope.SessionEpoch,
                    PacketType.ReconnectResponse, new Proto.ReconnectResponse { Ok = false, Reason = rejectReason },
                    reliable: true) });
                return;
            }

            int oldConnectionId = seat.ConnectionId;
            IReadOnlyList<RoomOutput> outputs = room.ExecuteCommand(envelope.Command);
            var batch = BuildOutputBatch(room, envelope.ConnectionId, envelope.SessionEpoch, outputs, extra: 2);

            batch[outputs.Count] = RoomOutboundEnvelope.FromSeatRebound(room.RoomId,
                room.NextOutboundSequence(), envelope.ConnectionId, envelope.SessionEpoch,
                new RoomSeatReboundItem(playerId, oldConnectionId, envelope.ConnectionId));
            batch[outputs.Count + 1] = BuildSend(room, envelope.ConnectionId, envelope.SessionEpoch, PacketType.ReconnectResponse,
                ReconnectResponder.Build(room.Runtime, playerId, _host.BuildHash), reliable: true);

            BindSeat(room, playerId, envelope.ConnectionId, envelope.SessionEpoch, resetAccount: true);
            room.PublishControlOutputs(batch);
        }

        private void ExecuteInput(RoomInstance room, RoomInputEnvelope envelope)
        {
            PlayerSession seat = room.Runtime.SeatOf(envelope.PlayerId);
            if (seat == null || seat.ConnectionId != envelope.ConnectionId
                || seat.Phase == SeatPhase.Disconnected)
            {
                _host.NoteMailboxStale();
                return;
            }

            long acceptedBefore = room.Runtime.Gate.AcceptedCount;
            IReadOnlyList<RoomOutput> outputs = room.ExecuteCommand(envelope.Command);
            if (outputs.Count > 0)
                room.PublishControlOutputs(BuildOutputBatch(room, envelope.ConnectionId, envelope.SessionEpoch, outputs));

            _host.Ops.CountAck(room.WorkerSeats[envelope.PlayerId].Broadcast.TryAcceptAck(envelope.Command.Input.AckSnapshot));
            if (room.Runtime.Gate.AcceptedCount > acceptedBefore)
                _host.Ops.CountAcceptedInput();
        }

        private static void ApplyControlSideEffects(RoomInstance room, RoomControlEnvelope envelope,
            IReadOnlyList<RoomOutput> outputs, RoomCommandKind kind)
        {
            if (kind == RoomCommandKind.Disconnect)
            {
                for (int p = 0; p < room.WorkerSeats.Length; p++) RefreshSeatFromRuntime(room, p);
                return;
            }
            for (int i = 0; i < outputs.Count; i++)
            {
                if (outputs[i] is not SignalOutput signal) continue;
                if (kind == RoomCommandKind.AuthenticatedJoin && signal.Signal is PlayerAdmitted admitted)
                    BindSeat(room, admitted.PlayerId, envelope.ConnectionId, envelope.SessionEpoch, resetAccount: true);
                if (kind == RoomCommandKind.RestoreAck && signal.Signal is SeatRestored)
                    room.Pipeline.RequestFullSnapshot();
            }
        }

        private static void Broadcast(RoomInstance room)
        {
            if (!room.Runtime.Started) return;
            if (room.Pipeline.BroadcastIfDue(room.Runtime.AuthSim.Frame, room.Runtime.AuthSim,
                room.Runtime.Gate, room.Runtime.EntityIdOf, room.SeatBroadcastable))
                room.Events.Publish(room.Runtime.AuthSim.Frame, room.SeatBroadcastable);
        }

        private static RoomOutboundEnvelope[] BuildOutputBatch(RoomInstance room, int originConnectionId,
            long originSessionEpoch, IReadOnlyList<RoomOutput> outputs, int extra = 0)
        {
            var batch = new RoomOutboundEnvelope[outputs.Count + extra];
            for (int i = 0; i < outputs.Count; i++)
                batch[i] = RoomOutboundEnvelope.FromOutput(room.RoomId, room.NextOutboundSequence(),
                    originConnectionId, originSessionEpoch, outputs[i]);
            return batch;
        }

        private void EnqueueSend(RoomInstance room, int connectionId, long sessionEpoch,
            PacketType type, IMessage message, bool reliable)
        {
            if (connectionId == RoomOutboundEnvelope.NoConnectionId) return;
            EnqueueOutbound(room, BuildSend(room, connectionId, sessionEpoch, type, message, reliable));
        }

        private static RoomOutboundEnvelope BuildSend(RoomInstance room, int connectionId, long sessionEpoch,
            PacketType type, IMessage message, bool reliable)
            => RoomOutboundEnvelope.FromSend(room.RoomId, room.NextOutboundSequence(),
                new RoomSendItem(connectionId, sessionEpoch, type, message, reliable));

        private static void EnqueueOutbound(RoomInstance room, in RoomOutboundEnvelope envelope)
        {
            if (room.Mailbox.EnqueueOutbound(envelope) != ActorMailboxEnqueueResult.Accepted)
                room.NoteOutboundRejected();
        }

        private static void BindSeat(RoomInstance room, int playerId, int connectionId,
            long sessionEpoch, bool resetAccount)
        {
            RoomBroadcastSeat view = room.WorkerSeats[playerId];
            view.ConnectionId = connectionId;
            view.SessionEpoch = sessionEpoch;
            view.Disconnected = false;
            if (resetAccount) view.Broadcast.Reset();
        }

        private static void RefreshSeatFromRuntime(RoomInstance room, int playerId)
        {
            PlayerSession seat = room.Runtime.SeatOf(playerId);
            RoomBroadcastSeat view = room.WorkerSeats[playerId];
            view.ConnectionId = seat?.ConnectionId ?? RoomOutboundEnvelope.NoConnectionId;
            view.Disconnected = seat == null || seat.Phase == SeatPhase.Disconnected;
        }
    }
}
