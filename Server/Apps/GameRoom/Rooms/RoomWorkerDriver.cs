using System;
using System.Collections.Generic;
using System.Threading;
using Google.Protobuf;
using LiteNet;
using LiteSync.Protocol;
using LiteSim;
using Server.Features.Room.Hosting;
using Server.Features.Room.Kernel;
using Proto = LiteSync.Protocol.Proto;

using LiteSync.Client;
using LiteSim.Match;
using Server.Apps.GameRoom;
using Server.Apps.GameRoom.Access;
using Server.Apps.GameRoom.Monitor;
using Server.Apps.GameRoom.Realtime;
using Server.Features.Realtime;

namespace Server.Apps.GameRoom.Rooms
{
    /// <summary>
    /// 宿主向 <see cref="RoomWorkerDriver"/> 提供的**窄端口**（P4 外提契约）。
    /// </summary>
    internal interface IRoomWorkerHost
    {
        /// <summary>Receives diagnostics sealed by the room owner.</summary>
        Server.Features.Diagnostics.RoomDiagnosticsService Diagnostics { get; }

        /// <summary>Ops 计数（ACK 归类 / 输入接受）。</summary>
        Ops Ops { get; }

        /// <summary>buildHash（重连响应里的版本确认）。</summary>
        string BuildHash { get; }

        /// <summary>Worker 执行形态下已执行的房间命令数 +1。</summary>
        void NoteWorkerCommand();

        /// <summary>完成的房间驱动轮次 +1。</summary>
        void NoteWorkerPump();

        /// <summary>陈旧入站/回传计数 +1（迟到 Join、代次不符的输入）。</summary>
        void NoteMailboxStale();
    }

    /// <summary>
    /// 房间 Worker **驱动体**（P4 从 <c>ServerHost</c> 外提。）。
    /// </summary>
    internal sealed class RoomWorkerDriver
    {
        private readonly IRoomWorkerHost _host;

        public RoomWorkerDriver(IRoomWorkerHost host)
        {
            _host = host ?? throw new ArgumentNullException(nameof(host));
        }

        /// <summary>
        /// Publish the owner observation before marking this drive complete.
        /// </summary>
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

        /// <summary>广播管线的发送钩子（装配期绑定；把一条发送意图入 Outbound 回传）。</summary>
        public void Send(RoomInstance room, IBroadcastSeat seat, PacketType type, IMessage message, bool reliable)
            => EnqueueSend(room, seat.ConnectionId, seat.SessionEpoch, type, message, reliable);

        /// <summary>
        /// Drain inbound lanes, giving control messages priority over input.
        /// </summary>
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

        /// <summary>Worker 侧执行一条控制命令并回传输出（入盒前的会话/路由校验归宿主）。</summary>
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
            if (envelope.OperatorAction is GmAction action)
            {
                switch (action.Kind)
                {
                    case GmActionKind.StartEarly:
                        int owner = room.FindOwner();
                        if (owner < 0) return;
                        command = RoomCommand.StartEarly(owner);
                        break;
                    case GmActionKind.Kick:
                        PlayerSession seat = room.Runtime.SeatOf(action.PlayerId);
                        if (seat == null || seat.Phase == SeatPhase.Disconnected) return;
                        kicked = room.WorkerSeats[action.PlayerId];
                        command = RoomCommand.Disconnect(seat.ConnectionId);
                        break;
                    case GmActionKind.SetRules:
                        room.Runtime.SetTestRules(action.Flags == 0 ? null : MatchTestRules.FromFlags(action.Flags));
                        return;
                    case GmActionKind.Abort:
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

            // 重连握手（Rebind）：席位/开局校验在 Worker 侧（宿主不读 Runtime 状态），走专用路径。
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
                // Nonterminal tick output stays ahead of that tick's broadcast.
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
            // This Worker is the only outbound producer; the host can only free slots.
            // Keep inputs moving after start when the entire start batch fits ahead of later broadcasts.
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

        /// <summary>
        /// 重连换绑（Worker 侧）：校验席位存在且对局进行中 → 执行 Rebind → 回传 SeatRebound（宿主更新会话映射/计 Ops）+ 成功响应；校验失败回传拒绝响应。
        /// </summary>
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

            // Apply the session mapping before sending the response.
            batch[outputs.Count] = RoomOutboundEnvelope.FromSeatRebound(room.RoomId,
                room.NextOutboundSequence(), envelope.ConnectionId, envelope.SessionEpoch,
                new RoomSeatReboundItem(playerId, oldConnectionId, envelope.ConnectionId));
            batch[outputs.Count + 1] = BuildSend(room, envelope.ConnectionId, envelope.SessionEpoch, PacketType.ReconnectResponse,
                ReconnectResponder.Build(room.Runtime, playerId, _host.BuildHash), reliable: true);

            BindSeat(room, playerId, envelope.ConnectionId, envelope.SessionEpoch, resetAccount: true);
            room.PublishControlOutputs(batch);
        }

        /// <summary>
        /// Worker 侧执行一条输入：先用 **Runtime 席位（唯一真相）** 做迟到校验（连接/相位），
        /// 再执行；ACK 记账进本席位广播记账（与宿主 owner 形态同一语义、同一实现）。
        /// </summary>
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
            if (outputs.Count > 0)              // 输入命令当前不产输出；防御性保留回传路径
                room.PublishControlOutputs(BuildOutputBatch(room, envelope.ConnectionId, envelope.SessionEpoch, outputs));

            _host.Ops.CountAck(room.WorkerSeats[envelope.PlayerId].Broadcast.TryAcceptAck(envelope.Command.Input.AckSnapshot));
            if (room.Runtime.Gate.AcceptedCount > acceptedBefore)
                _host.Ops.CountAcceptedInput();
        }

        /// <summary>命令执行后的席位侧效应（Worker 单线程）：进房/恢复刷新广播席位槽；断线刷新全部席位。</summary>
        private static void ApplyControlSideEffects(RoomInstance room, RoomControlEnvelope envelope,
            IReadOnlyList<RoomOutput> outputs, RoomCommandKind kind)
        {
            if (kind == RoomCommandKind.Disconnect)
            {
                // Runtime 断线会移除 connection→player 映射，只能全量刷新（断线低频，代价可忽略）。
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

        /// <summary>Worker 侧广播：权威步进后拉取（§8.2 房间单线程；Restoring 席位抑制由 Runtime 相位判定）。
        /// 状态面与事件面**同节拍**（事件批只在状态真的广播了这一帧才发——两条平面时间轴一致）。</summary>
        private static void Broadcast(RoomInstance room)
        {
            if (!room.Runtime.Started) return;
            room.Pipeline.BroadcastIfDue(room.Runtime.AuthSim.Frame, room.Runtime.AuthSim,
                room.Runtime.Gate, room.Runtime.EntityIdOf, room.SeatBroadcastable);
            if (room.Pipeline.BroadcastedThisFrame)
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

        /// <summary>发送意图入 Outbound（快照/响应；宿主解析会话、编码并经 Transport 发送）。</summary>
        private void EnqueueSend(RoomInstance room, int connectionId, long sessionEpoch,
            PacketType type, IMessage message, bool reliable)
        {
            if (connectionId == RoomOutboundEnvelope.NoConnectionId) return;   // 未绑定连接：没有发送对象
            EnqueueOutbound(room, BuildSend(room, connectionId, sessionEpoch, type, message, reliable));
        }

        private static RoomOutboundEnvelope BuildSend(RoomInstance room, int connectionId, long sessionEpoch,
            PacketType type, IMessage message, bool reliable)
            => RoomOutboundEnvelope.FromSend(room.RoomId, room.NextOutboundSequence(),
                new RoomSendItem(connectionId, sessionEpoch, type, message, reliable));

        /// <summary>
        /// 回传入盒（有界，满/关闭显式计数不静默丢）。快照的发送记账已在管线内前推——
        /// 入盒被拒的帧按"已发出"计（背压偏保守：宁可多压不放松）。
        /// </summary>
        private static void EnqueueOutbound(RoomInstance room, in RoomOutboundEnvelope envelope)
        {
            if (room.Mailbox.EnqueueOutbound(envelope) != ActorMailboxEnqueueResult.Accepted)
                room.NoteOutboundRejected();
        }

        /// <summary>绑定广播席位槽到连接（进房/换绑；代次随命令信封）。</summary>
        private static void BindSeat(RoomInstance room, int playerId, int connectionId,
            long sessionEpoch, bool resetAccount)
        {
            RoomBroadcastSeat view = room.WorkerSeats[playerId];
            view.ConnectionId = connectionId;
            view.SessionEpoch = sessionEpoch;
            view.Disconnected = false;
            if (resetAccount) view.Broadcast.Reset();
        }

        /// <summary>从 Runtime 席位刷新广播席位槽的连接事实（断线等；连接未变时代次保留）。</summary>
        private static void RefreshSeatFromRuntime(RoomInstance room, int playerId)
        {
            PlayerSession seat = room.Runtime.SeatOf(playerId);
            RoomBroadcastSeat view = room.WorkerSeats[playerId];
            view.ConnectionId = seat?.ConnectionId ?? RoomOutboundEnvelope.NoConnectionId;
            view.Disconnected = seat == null || seat.Phase == SeatPhase.Disconnected;
        }
    }
}
