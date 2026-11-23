using System;
using LiteProtocol;
using LiteCodec;
using LiteCodec.Input;
using LiteProtocol.Proto;
using LiteSim.Input;
using Server.Features.Room.Hosting;
using Server.Features.Room.Kernel;
using Server.Apps.GameRoom.Rooms.Admission;
using Proto = LiteProtocol.Proto;

namespace Server.Apps.GameRoom.Rooms
{
    /// <summary>
    /// 入站包体边界、包速率、会话触碰与解码分发。
    /// </summary>
    internal sealed class InboundHandlers
    {
        private readonly IInboundCoreHost _host;
        private readonly InboundJoinHandlers _join;
        private readonly InboundReconnectHandlers _reconnect;

        private readonly SimInputFrame[] _batchFrames = new SimInputFrame[ClientInputBatch.MaxFrames];
        private ClientInputBatch _inputBatch;

        public InboundHandlers(IInboundCoreHost host, InboundJoinHandlers join, InboundReconnectHandlers reconnect)
        {
            _host = host;
            _join = join;
            _reconnect = reconnect;
        }

        public void OnData(int connectionId, ArraySegment<byte> data, bool reliable)
        {
            long now = _host.BeginInbound();

            // P0-3 包体硬边界：长度限制在 protobuf 解析**之前**（超长包不进解析器 = 不给"解析耗尽内存"留门）
            if (data.Count > _host.MaxInboundPacketBytes)
            {
                _host.Ops.NotePacketOversized();
                return;
            }

            // 分层限流·Session 维度·包速率：单热连接灌包被限速**静默丢弃**——
            // 不回应（对洪水响应即放大），计数在 <see cref="RateLimiter.RejectedSessionPackets"/>。
            if (!_host.RateLimit.TryAcquireSessionPacket(connectionId, now)) return;

            Session session = _host.Sessions.GetOrAddOnFirstPacket(connectionId, now);
            if (session == null) return;
            if (session.Disconnected) return;
            session.Touch(now);

            if (!PacketCodec.TryDecode(data, out PacketType type, out Google.Protobuf.IMessage message))
            {
                _host.Ops.NotePacketRejected();                                 // 未知类型/截断/坏 proto：计数（P0-3 统一拒绝并计数）
                return;
            }

            switch (type)
            {
                case PacketType.Join:
                    _join.Handle(session, (Proto.JoinRequest)message, now);
                    break;
                case PacketType.Input:
                    HandleInput(session, (InputMessage)message);
                    break;
                case PacketType.MismatchReport:
                    HandleMismatch(session, (Proto.MismatchReport)message);
                    break;
                case PacketType.ReconnectRequest:
                    _reconnect.Handle(session, (Proto.ReconnectRequest)message, now);
                    break;
                case PacketType.RestoreComplete:
                    HandleRestoreComplete(session);
                    break;
                case PacketType.Leave:
                    HandleLeave(session);
                    break;
                case PacketType.StartMatchRequest:
                    HandleStartMatchRequest(session);
                    break;
                case PacketType.Heartbeat:
                    HandleHeartbeat(session, (Proto.Heartbeat)message);
                    break;
            }
        }

        /// <summary>
        /// RTT/丢包探针回声（Unreliable）：**原样回显** client_time——客户端据此配对算 RTT/丢包千分比。
        /// 保活由 kcp2k 内建 Ping/Timeout 承担，本包不参与保活，故除回显外不做任何处置（限流在入站层）。
        /// </summary>
        private void HandleHeartbeat(Session session, Proto.Heartbeat heartbeat)
        {
            _host.Diagnostics.SendToSession(session, PacketType.Heartbeat,
                new Proto.Heartbeat { ClientTime = heartbeat.ClientTime }, reliable: false);
        }

        private void HandleInput(Session session, InputMessage msg)
        {
            if (session.PlayerId < 0) return;

            _host.Rooms.ObserveInputAck(session, msg.AckSnapshot);

            // proto → 纯数据（App 职责；Runtime 不见 proto）。
            int raw = InputPacker.UnpackFrames(msg, _batchFrames);
            _inputBatch.Frame = msg.Frame;
            _inputBatch.AckSnapshot = msg.AckSnapshot;
            _inputBatch.ViewFrame = msg.ViewFrame;
            _inputBatch.Count = raw;
            _inputBatch.Frames = _batchFrames;

            _host.Rooms.SubmitInput(session, in _inputBatch);
        }

        /// <summary>和解上报：只汇总计数（Ops 输出和解触发率）。</summary>
        private void HandleMismatch(Session session, Proto.MismatchReport report)
        {
            if (session.PlayerId < 0) return;
            _host.Ops.NoteMismatch(report.Frame);
            _host.Diagnostics.NoteMismatch(session.RoomId, report.Frame);
        }

        /// <summary>恢复完成 ACK（§9.3 步骤 6）：席位 Restoring → Active——增量广播自此恢复该席位。</summary>
        private void HandleRestoreComplete(Session session)
        {
            if (session.PlayerId < 0) return;
            _host.Rooms.RestoreComplete(session);
        }

        private void HandleLeave(Session session) => _host.Rooms.Leave(session);

        /// <summary>
        /// 仅已入座会话可发起开局请求；房间端判定发起者是否为房主。
        /// </summary>
        private void HandleStartMatchRequest(Session session)
        {
            if (session.PlayerId < 0 || session.JoinPending) return;      // 未入座/进房中：无发起资格
            _host.Rooms.StartMatch(session);
        }
    }
}
