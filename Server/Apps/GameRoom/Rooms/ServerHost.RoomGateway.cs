using System;
using System.Threading;
using LiteSync.Protocol;
using Server.Features.Room.Hosting;
using Server.Features.Room.Kernel;
using Server.Apps.GameRoom.Access;
using Server.Apps.GameRoom.Realtime;
using Server.Features.Realtime;

namespace Server.Apps.GameRoom.Rooms
{
    public sealed partial class ServerHost : IRoomGateway
    {
        int IRoomGateway.RoomCount => _registry.Count;

        RoomJoinResult IRoomGateway.Join(Session session, string roomId, JoinPrincipal principal, string buildHash,
            out int roomMapId)
        {
            roomMapId = 0;
            RoomInstance room = GetRoomInstance(roomId);
            if (_mailboxRouting && room != null)
            {
                ActorMailboxEnqueueResult admission = _controlRouter.CheckAdmission(room.Address);
                if (admission != ActorMailboxEnqueueResult.Accepted)
                {
                    // Join 对外统一报满；计数仍区分队列已满与关闭。
                    CountMailboxAdmissionFailure(admission);
                    return RoomJoinResult.ControlQueueFull;
                }
            }

            int requestedMapId = principal?.MapId ?? 0;
            bool createdRoom = false;
            if (room == null)
            {
                if (OpenRoomInstance(roomId, requestedMapId, principal?.ExpectedPlayers ?? 0, principal?.Template) == null)
                    return RoomJoinResult.RoomUnavailable;
                room = GetRoomInstance(roomId);
                createdRoom = room != null;
            }
            else if (requestedMapId > 0 && room.Observation.MapId != requestedMapId)
            {
                roomMapId = room.Observation.MapId;
                return RoomJoinResult.MapMismatch;
            }

            RoomCommand command = RoomCommand.Join(session.ConnectionId);
            if (!_mailboxRouting)
            {
                session.Principal = principal;
                session.BuildHash = buildHash;
                SubmitCommandTo(room, command, joinContext: session);
                return RoomJoinResult.Accepted;
            }

            JoinPrincipal previousPrincipal = session.Principal;
            string previousBuildHash = session.BuildHash;
            session.JoinPending = true;
            if (!TrySubmitCommandTo(room, command, joinContext: session))
            {
                session.JoinPending = false;
                session.Principal = previousPrincipal;
                session.BuildHash = previousBuildHash;
                if (createdRoom) RemoveEmptyRoom(room);
                return RoomJoinResult.ControlQueueUnavailable;
            }

            session.Principal = principal;
            session.BuildHash = buildHash;
            return RoomJoinResult.Accepted;
        }

        void IRoomGateway.ObserveInputAck(Session session, int ackFrame)
        {
            // 入盒路径消费时才记账，避免拒绝输入仍前推 ACK。
            if (!_mailboxRouting)
                _ops.CountAck(session.TryAcceptAck(ackFrame));
        }

        void IRoomGateway.SubmitInput(Session session, in ClientInputBatch input)
        {
            RoomInstance room = GetRoomInstance(session.RoomId);
            if (room == null) return;

            if (_mailboxRouting)
            {
                TrySubmitCommandTo(room, RoomCommand.ClientInput(session.PlayerId, input), session);
                return;
            }

            long acceptedBefore = room.Runtime.Gate.AcceptedCount;
            SubmitCommandTo(room, RoomCommand.ClientInput(session.PlayerId, input));
            if (room.Runtime.Gate.AcceptedCount > acceptedBefore)
                _ops.CountAcceptedInput();
        }

        void IRoomGateway.RestoreComplete(Session session)
            => TrySubmitCommandTo(GetRoomInstance(session.RoomId), RoomCommand.RestoreAck(session.PlayerId), session);

        void IRoomGateway.Leave(Session session)
        {
            RoomInstance room = GetRoomInstance(session.RoomId);
            RoomCommand command = RoomCommand.Disconnect(session.ConnectionId);
            if (TrySubmitCommandTo(room, command, session))
            {
                session.Disconnected = true;
            }
            else if (_mailboxRouting)
            {
                // 满载时保留断线事实，等 owner 按 Control FIFO 重试。
                session.Disconnected = true;
                _pendingDisconnects.Enqueue(room, session);
            }
        }

        void IRoomGateway.StartMatch(Session session)
        {
            RoomInstance room = GetRoomInstance(session.RoomId);
            if (room != null)
                TrySubmitCommandTo(room, RoomCommand.StartEarly(session.PlayerId), session);
        }

        string IRoomGateway.Reconnect(Session session, string oneTimeToken, long now)
        {
            const string invalidTicket = "票据无效或已过期";
            int playerId;
            string roomId;
            bool valid = _mailboxRouting
                ? _reconnects.TryPeek(oneTimeToken, out playerId, out roomId)
                : _reconnects.TryConsume(oneTimeToken, out playerId, out roomId);
            if (!valid) return invalidTicket;

            RoomInstance room = GetRoomInstance(roomId);
            if (room == null) return "票据与房间不符";

            if (_mailboxRouting)
            {
                ActorMailboxEnqueueResult precheck = _controlRouter.CheckAdmission(room.Address);
                if (precheck != ActorMailboxEnqueueResult.Accepted)
                    return RejectReconnectAdmission(precheck);
            }

            // Worker 形态不从宿主读 Runtime 席位；校验、重绑及响应均由归属 Worker 驱动。
            int oldConnectionId = RoomOutboundEnvelope.NoConnectionId;
            if (!_workerExecution)
            {
                if (!room.Runtime.TryGetSeat(playerId, out PlayerSession seat)) return "席位不存在";
                if (!room.Runtime.Started) return "房间不在进行中";
                oldConnectionId = seat.ConnectionId;
            }

            RoomCommand command = RoomCommand.Rebind(playerId, session.ConnectionId);
            if (_mailboxRouting)
            {
                ActorMailboxEnqueueResult admission;
                try
                {
                    // 工厂只在容量锁内确认未满/未关闭后运行，拒绝入盒不会消费票据。
                    admission = _controlRouter.Post(room.Address, () =>
                        ConsumeReconnectTicket(room, session, oneTimeToken, playerId, roomId, command, now));
                }
                catch (ReconnectTicketRaceException)
                {
                    return invalidTicket;
                }

                if (admission != ActorMailboxEnqueueResult.Accepted)
                    return RejectReconnectAdmission(admission);

                if (_workerExecution)
                    return null;

                // 等 Runtime 完成重绑后才发送响应，即使普通入盒采用延迟消费。
                DrainActorMailbox(room);
                DisconnectPreviousSession(oldConnectionId, session);
            }
            else
            {
                DisconnectPreviousSession(oldConnectionId, session);
                SubmitCommandTo(room, command);
            }

            BindReconnectedSeat(room, playerId, session);
            SendToSession(session, PacketType.ReconnectResponse,
                ReconnectResponder.Build(room.Runtime, playerId, ServerBuildHash), reliable: true);
            _ops.NoteReconnectServed();
            return null;
        }

        private sealed class ReconnectTicketRaceException : Exception { }

        private RoomControlEnvelope ConsumeReconnectTicket(RoomInstance room, Session session,
            string oneTimeToken, int playerId, string roomId, in RoomCommand command, long now)
        {
            if (!_reconnects.TryConsume(oneTimeToken, out int consumedPlayer, out string consumedRoom)
                || consumedPlayer != playerId || !string.Equals(consumedRoom, roomId, StringComparison.Ordinal))
                throw new ReconnectTicketRaceException();

            return RoomControlEnvelope.FromCommand(room.RoomId, session.ConnectionId, playerId, session.Epoch,
                now, command, expectRebindResponse: _workerExecution);
        }

        private void DisconnectPreviousSession(int oldConnectionId, Session session)
        {
            if (oldConnectionId != RoomOutboundEnvelope.NoConnectionId && oldConnectionId != session.ConnectionId
                && _sessions.TryGet(oldConnectionId, out Session old))
                old.Disconnected = true;
        }

        private string RejectReconnectAdmission(ActorMailboxEnqueueResult admission)
        {
            CountMailboxAdmissionFailure(admission);
            return admission == ActorMailboxEnqueueResult.RejectedFull ? "房间控制队列已满" : "房间控制队列已关闭";
        }

        private void CountMailboxAdmissionFailure(ActorMailboxEnqueueResult admission)
        {
            if (admission == ActorMailboxEnqueueResult.RejectedFull)
                Interlocked.Increment(ref _mailboxRejectedFull);
            else
                Interlocked.Increment(ref _mailboxClosed);
        }
    }
}
