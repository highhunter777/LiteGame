using System;
using Google.Protobuf;
using LiteNet.Transport;
using LiteProtocol.Diagnostics;
using LiteProtocol;
using LiteCodec;
using Server.Apps.GameRoom.Rooms.Admission;
using Server.Apps.GameRoom.Monitor;
using Server.Apps.GameRoom.Storage;
using Server.Features.Logging;
using Server.Features.Room.Hosting;
using Server.Features.Room.Kernel;
using Proto = LiteProtocol.Proto;

namespace Server.Apps.GameRoom.Rooms
{
    internal sealed class RoomOutputApplier
    {
        private readonly IRoomTransport _transport;
        private readonly SessionRegistry _sessions;
        private readonly ReconnectService _reconnects;
        private readonly RoomLifecycle _rooms;
        private readonly Ops _ops;
        private readonly ISettlementOutbox _settlementOutbox;
        private readonly Action<RoomInstance, int, Session> _applyStaleWorkerJoin;
        private readonly Action _noteMailboxStale;

        public RoomOutputApplier(IRoomTransport transport, SessionRegistry sessions, ReconnectService reconnects,
            RoomLifecycle rooms, Ops ops, ISettlementOutbox settlementOutbox,
            Action<RoomInstance, int, Session> applyStaleWorkerJoin, Action noteMailboxStale)
        {
            _transport = transport;
            _sessions = sessions;
            _reconnects = reconnects;
            _rooms = rooms;
            _ops = ops;
            _settlementOutbox = settlementOutbox;
            _applyStaleWorkerJoin = applyStaleWorkerJoin;
            _noteMailboxStale = noteMailboxStale;
        }

        public void SendToSession(Session session, PacketType type, IMessage message, bool reliable)
        {
            _transport.SendTo(session.ConnectionId, new ArraySegment<byte>(PacketCodec.Encode(type, message)), reliable);
        }

        public void SendRawToSession(Session session, ArraySegment<byte> packet, bool reliable)
        {
            _transport.SendTo(session.ConnectionId, packet, reliable);
        }

        // The host thread applies outbound facts; the room is explicit even for terminal output.
        public void ApplyOutbound(RoomInstance room, in RoomOutboundEnvelope envelope)
        {
            switch (envelope.Item)
            {
                case RoomOutputItem outputItem:
                    ApplyWorkerOutput(room, envelope, outputItem.Output);
                    break;
                case RoomSendItem sendItem:
                    ApplyWorkerSend(sendItem);
                    break;
                case RoomSeatReboundItem reboundItem:
                    ApplyWorkerSeatRebound(room, envelope, reboundItem);
                    break;
                case RoomDisconnectItem:
                    if (ResolveOriginSession(envelope) is Session kicked && !kicked.Disconnected)
                        _transport.Disconnect(kicked.ConnectionId);
                    break;
            }
        }

        /// <summary>
        /// 应用回传纯输出。
        /// </summary>
        private void ApplyWorkerOutput(RoomInstance room, in RoomOutboundEnvelope envelope, RoomOutput output)
        {
            if (output is SignalOutput signal && signal.Signal is PlayerAdmitted)
            {
                Session joinSession = ResolveOriginSession(envelope);
                if (joinSession == null || !joinSession.JoinPending || joinSession.Disconnected)
                {
                    if (joinSession != null && joinSession.Disconnected)
                    {
                        // 与 Control lane 迟到 Join 的清场同款（DrainControlEnvelope）：断线会话的
                        // JoinPending 若不清，会拖住 AnyJoinPending 扫描进而延迟其他房间的动态预留回滚。
                        joinSession.JoinPending = false;
                        joinSession.Principal = null;
                        joinSession.BuildHash = null;
                    }
                    _applyStaleWorkerJoin(room, envelope.OriginConnectionId, joinSession);
                    return;
                }
                ApplySignal(room, signal, joinSession);
                return;
            }
            ApplyOutput(room, output, ResolveOriginSession(envelope));
        }

        /// <summary>回传信封的来源会话解析（代次不符/已消失 → null）。</summary>
        private Session ResolveOriginSession(in RoomOutboundEnvelope envelope)
        {
            if (envelope.OriginConnectionId == RoomOutboundEnvelope.NoOrigin) return null;
            if (!_sessions.TryGet(envelope.OriginConnectionId, out Session session)) return null;
            if (envelope.OriginSessionEpoch != 0 && session.Epoch != envelope.OriginSessionEpoch) return null;
            return session;
        }

        /// <summary>应用回传发送：按连接（+代次）解析会话，编码并经 Transport 发送。</summary>
        private void ApplyWorkerSend(RoomSendItem send)
        {
            if (!_sessions.TryGet(send.ConnectionId, out Session session)) return;
            if (send.SessionEpoch != 0 && session.Epoch != send.SessionEpoch) return;   // 连接复用后的迟到帧
            if (session.Disconnected) return;                                           // 宿主已知断线：不发送
            if (send.RawPacket != null)
            {
                _transport.SendTo(send.ConnectionId, new ArraySegment<byte>(send.RawPacket), send.Reliable);
                return;
            }
            _transport.SendTo(send.ConnectionId,
                new ArraySegment<byte>(PacketCodec.Encode(send.Type, send.Message)), send.Reliable);
        }

        /// <summary>
        /// 应用重连落定：新连接接管席位（会话映射更新），旧连接失效；计 Ops。
        /// 来源会话解析失败（新连接已消失）时仍让旧连接失效——后续 Disconnect 命令会收尾。
        /// </summary>
        private void ApplyWorkerSeatRebound(RoomInstance room, in RoomOutboundEnvelope envelope, RoomSeatReboundItem rebound)
        {
            if (rebound.OldConnectionId != RoomOutboundEnvelope.NoConnectionId
                && rebound.OldConnectionId != rebound.NewConnectionId
                && _sessions.TryGet(rebound.OldConnectionId, out Session old))
                old.Disconnected = true;

            Session session = ResolveOriginSession(envelope);
            if (session == null)
            {
                _noteMailboxStale();
                return;
            }
            RoomSeatBindings.Rebind(room, rebound.PlayerId, session);
            _ops.NoteReconnectServed();
        }

        public void ApplyOutput(RoomInstance room, RoomOutput output, Session joinContext)
        {
            switch (output)
            {
                case SignalOutput so:
                    ApplySignal(room, so, joinContext);
                    break;
                case StartRejectedOutput sr:                         // 开房裁决：提前开局被拒 → 回发起者信令
                {
                    Session starter = room != null && sr.PlayerId >= 0 && sr.PlayerId < room.Seats.Length
                        ? room.Seats[sr.PlayerId]
                        : null;
                    if (starter != null && !starter.Disconnected)
                        SendToSession(starter, PacketType.StartMatchResponse,
                            new Proto.StartMatchResponse { Ok = false, Reason = sr.Reason }, reliable: true);
                    break;
                }
                case JoinRejectedOutput jr:
                    RoomInstance rejectedRoom = room;
                    if (_sessions.TryGet(jr.ConnectionId, out Session rejectedSession))
                    {
                        // 房间侧拒绝（房间运行时的判定）——与宿主侧同键记录对齐（§8「可诊断」）
                        DiagTrace.Emit(DiagStage.Room, DiagCode.JoinRejectedRoom,
                            DiagTrace.JoinKey(rejectedRoom?.RoomId ?? rejectedSession.RoomId,
                                rejectedSession.PlayerId, rejectedSession.BuildHash),
                            jr.Reason);
                        rejectedSession.JoinPending = false;
                        if (rejectedSession.PlayerId < 0)
                        {
                            rejectedSession.Principal = null;
                            rejectedSession.BuildHash = null;
                        }
                    }
                    _ops.NoteReject();
                    HostLog.Warn("Reject", $"conn {jr.ConnectionId}: {jr.Reason}");   // 只打原因（P0-3）
                    // 动态房间是在 Join admission 时预留的；若 Runtime 在消费 命令时拒绝（例如房间已在排空/终态），释放仍为空的预留， 避免无效 roomId 占满 MaxRooms。
                    if (!_rooms.RemoveEmptyRoom(rejectedRoom) && rejectedRoom?.WorkerExecution == true && rejectedRoom.IsDynamic)
                        rejectedRoom.MarkStaleJoinRollback();
                    break;
                case MatchStateChangedOutput mcs:
                    // §9.1/§13.1 结构化事件：低频迁移只在日志记录，不进指标高基数标签
                    _ops.NoteMatchStateChanged();
                    HostLog.Info("Match", $"room={mcs.MatchId} {mcs.From}->{mcs.To} reason={mcs.Reason} frame={mcs.Frame} nowMs={mcs.NowMs}");
                    break;
                case RoomAbortedOutput ra:
                {
                    // 终态中止的客户端信令（复用 MatchEnded——客户端既有终局链路；无结果可结算，Players 空）。
                    if (room == null) break;
                    var aborted = HandshakePacker.BuildAbortedMatchEnded(ra);
                    for (int p = 0; p < room.Seats.Length; p++)
                    {
                        Session member = room.Seats[p];
                        if (member == null || member.Disconnected) continue;
                        SendToSession(member, PacketType.MatchEnded, aborted, reliable: true);
                    }
                    HostLog.Info("Match", $"房间中止信令已发：room={ra.MatchId} reason={ra.Reason} frame={ra.Frame}");
                    break;
                }
                case SettlementReadyOutput sr:
                    _ops.NoteSettlementReady();
                    SendMatchResult(room, sr.Summary);
                    // 联机测试房批：测试房（带模板建、不进大厅）**不产出结算/战绩**——客户端仍收 MatchEnded
                    // （结算页按"无结果"展示），与 abort 路径同口径。判据与大厅过滤同为房间实例的隐藏标记。
                    if (room.IsHidden == true)
                    {
                        HostLog.Info("Settle", $"测试房跳过结算入盒：room={sr.Summary.MatchId} end={sr.Summary.EndReason}");
                        break;
                    }
                    HostLog.Info("Settle", $"room={sr.Summary.MatchId} seed={sr.Summary.Seed} finalFrame={sr.Summary.FinalFrame} end={sr.Summary.EndReason} seats={sr.Summary.SeatPlayerIds.Length}");
                    // §11.3"本地持久 Outbox"：冻结事实入盒（幂等/有界/失败显式计数——不抛进权威循环，
                    // §6"持久化写入不得阻塞/炸掉 Room Worker"）。null = 未装配。
                    if (_settlementOutbox != null)
                    {
                        // 席位账号映射（《上云测试》裁决点①）：从当前房间席位会话取得、随行持久化——
                        // 提交管道重启续投不丢账号归属；取不到（旧会话/未认证）→ 空串（Meta 如实拒绝）。
                        string[] seatAccountIds = RoomSeatBindings.BuildAccountIds(room, sr.Summary);
                        switch (_settlementOutbox.Enqueue(sr.Summary, seatAccountIds))
                        {
                            case SettlementOutboxResult.Appended:
                                _ops.NoteSettlementJournaled();
                                break;
                            case SettlementOutboxResult.Duplicate:
                                _ops.NoteSettlementOutboxDuplicate();
                                break;
                            case SettlementOutboxResult.RejectedFull:
                                _ops.NoteSettlementOutboxRejected();
                                HostLog.Warn("Settle", $"Outbox 容量满拒（计数不丢）：{sr.Summary.MatchId}");
                                break;
                            default:
                                _ops.NoteSettlementOutboxFailed();
                                HostLog.Error("Settle", $"Outbox 写入失败（介质故障，计数不丢）：{sr.Summary.MatchId}");
                                break;
                        }
                    }
                    break;
            }
        }

        private void SendMatchResult(RoomInstance room, MatchResultSummary summary)
        {
            if (room == null) return;
            // 打包单源（HandshakePacker——与本地服共一份）：字段面漂移结构性消除，席位遍历/落盒归宿主。
            var message = HandshakePacker.BuildMatchEnded(summary);
            foreach (Session member in room.Seats)
                if (member != null && !member.Disconnected)
                    SendToSession(member, PacketType.MatchEnded, message, reliable: true);
        }

        /// <summary>席位显示名占位前缀（房间页玩家列表"玩家{k}"；与客户端局内 PlayerIdentity 同口径，
        /// G3 Profile 接真昵称时两处来源一并更替）。</summary>
        private const string SeatDisplayNamePrefix = "玩家";

        private void ApplySignal(RoomInstance room, SignalOutput so, Session joinContext)
        {
            switch (so.Signal)
            {
                case PlayerAdmitted pa:
                {
                    if (room == null) break;
                    Session session = joinContext ?? (pa.PlayerId < room.Seats.Length ? room.Seats[pa.PlayerId] : null);
                    if (session == null) break;
                    RoomSeatBindings.Admit(room, pa.PlayerId, session);

                    // E3 重连票据（一次性）：进房成功才发——重连时凭它换权威快照（§5.6 首选路径的服务器侧能力）
                    string ticket = _reconnects.Issue(pa.PlayerId, room.RoomId);
                    // 回执 proto 单源（HandshakePacker，与本地服共一份——凭据/房事实经参数注入，字段面不可能再两端漂移）
                    SendToSession(session, PacketType.JoinAck, HandshakePacker.BuildJoinAck(pa, ticket,
                        (int)(_reconnects.TtlMs / 1000), room.Runtime?.MapId ?? 0,
                        room.Runtime?.ExpectedPlayers ?? 0,
                        room.Runtime?.Config.SnapshotHz ?? global::LiteProtocol.ProtocolConstants.DefaultSnapshotHz), reliable: true);
                    break;
                }
                case MatchStarted ms:
                {
                    if (room == null) break;
                    for (int p = 0; p < room.Seats.Length; p++)
                    {
                        Session member = room.Seats[p];
                        if (member == null || member.Disconnected) continue;
                        SendToSession(member, PacketType.StartGame, HandshakePacker.BuildStartGame(ms), reliable: true);
                    }
                    break;
                }
                case SeatRestored:
                {
                    _ops.NoteRestoreCompleted();              // §9.3 步骤 6：席位回 Active——增量广播恢复
                    if (!room.WorkerExecution) room.Pipeline.RequestFullSnapshot();
                    break;
                }
                case Server.Features.Room.Kernel.OwnerChanged oc:                  // 房主迁移：可靠广播——UI 换"开始对局"按钮归属
                {                                                        // （限定信号类型——与 Proto.OwnerChanged 同名二义）
                    if (room == null) break;
                    for (int p = 0; p < room.Seats.Length; p++)
                    {
                        Session member = room.Seats[p];
                        if (member == null || member.Disconnected) continue;
                        SendToSession(member, PacketType.OwnerChanged,
                            new Proto.OwnerChanged { PlayerId = oc.PlayerId }, reliable: true);
                    }
                    break;
                }
                case SeatsChanged sc:                                     // 席位实时面：可靠广播——房间页玩家列表全量快照
                {
                    if (room == null) break;

                    // 同步释放会话槽与路由字段，防止命令投给已释放的席位。
                    for (int p = 0; p < room.Seats.Length; p++)
                    {
                        Session released = room.Seats[p];
                        if (released == null) continue;
                        bool present = false;
                        for (int i = 0; i < sc.Seats.Length; i++)
                            if (sc.Seats[i].PlayerId == p) { present = true; break; }
                        if (present) continue;
                        RoomSeatBindings.Release(room, p);
                    }

                    var seats = new Proto.RoomSeats();
                    for (int i = 0; i < sc.Seats.Length; i++)
                    {
                        seats.Seats.Add(new Proto.SeatInfo
                        {
                            PlayerId = sc.Seats[i].PlayerId,
                            // 占位名（与客户端局内 PlayerIdentity.PlaceholderNamePrefix 同口径：玩家{k}，k=席序+1
                            //——完整房间下席序=实体序；G3 Profile 接真昵称时两处来源一并更替）
                            DisplayName = SeatDisplayNamePrefix + (sc.Seats[i].PlayerId + 1),
                            Connected = sc.Seats[i].Connected,
                        });
                    }
                    for (int p = 0; p < room.Seats.Length; p++)
                    {
                        Session member = room.Seats[p];
                        if (member == null || member.Disconnected) continue;
                        SendToSession(member, PacketType.RoomSeats, seats, reliable: true);
                    }
                    break;
                }
            }
        }
    }
}
