using System;
using LiteProtocol.Diagnostics;
using Server.Features.Room.Hosting;
using Server.Apps.GameRoom.Rooms;
using Proto = LiteProtocol.Proto;

namespace Server.Apps.GameRoom.Rooms.Admission
{
    /// <summary>
    /// Join 准入及拒绝诊断；通过后交房间端处理。
    /// </summary>
    internal sealed class InboundJoinHandlers
    {
        private readonly IInboundJoinHost _host;

        /// <summary>票据拒绝分类计数（索引 = <see cref="JoinTicketRejection"/> 值）。
        /// 槽位数由枚举推出，避免新增分类时越界。</summary>
        private readonly int[] _ticketRejections =
            new int[Enum.GetValues(typeof(JoinTicketRejection)).Length];

        public InboundJoinHandlers(IInboundJoinHost host)
        {
            _host = host;
        }

        /// <summary>
        /// 忽略已入座或正在处理 Join 的会话。
        /// </summary>
        public void Handle(Session session, Proto.JoinRequest join, long now)
        {
            if (session.PlayerId >= 0 || session.JoinPending) return;         // 重复/排队中的 Join 忽略

            // 准入链（IP 频率 → 字段边界 → token → 版本 → 票据 → 账号频率）已独立为 JoinAdmissionGate：它是"消耗权威资源之前"的纯判定，不建房/不入队/不写 Session。
            var decision = _host.Admission.Evaluate(in join, session.ConnectionId, now);
            if (!decision.Admitted)
            {
                // 票据拒绝带分类计数（Ops 周期行）；其余拒绝只进通用 Rejects。
                if (decision.TicketRejection.HasValue) CountTicketRejection(decision.TicketRejection.Value);
                if (_host.Draining && decision.Code == DiagCode.JoinRejectedAdmission) _host.Ops.NoteRejectWhileDraining();
                _host.Diagnostics.RejectJoin(session, in join, decision.Stage, decision.Code, decision.Reason);
                return;
            }

            if (_host.Draining)
            {
                _host.Ops.NoteRejectWhileDraining();      // Rejects 由 Reject() 记，此处只记排空专属分类
                _host.Diagnostics.RejectJoin(session, in join, DiagStage.Room, DiagCode.JoinRejectedAdmission, "服务排空中：不接受新进房");
                return;
            }

            IRoomGateway rooms = _host.Rooms;
            RoomJoinResult result = rooms.Join(session, join.RoomId, decision.Principal, join.BuildHash, out int roomMapId);
            if (result == RoomJoinResult.Accepted) return;

            (string code, string reason) = result switch
            {
                RoomJoinResult.RoomUnavailable => (DiagCode.JoinRejectedRoom, string.IsNullOrEmpty(join.RoomId)
                    ? "房间号缺失" : $"房间不可用：{join.RoomId}（在册 {rooms.RoomCount}/{rooms.MaxRooms}）"),
                RoomJoinResult.MapMismatch => (DiagCode.JoinRejectedRoom,
                    $"房间地图与票据请求不符：房 map_id={roomMapId} 票据 map_id={decision.Principal.MapId}"),
                RoomJoinResult.ControlQueueFull => (DiagCode.JoinRejectedAdmission, "房间控制队列已满"),
                RoomJoinResult.ControlQueueUnavailable => (DiagCode.JoinRejectedAdmission, "房间控制队列不可用"),
                _ => throw new InvalidOperationException($"Unexpected room join result: {result}")
            };
            _host.Diagnostics.RejectJoin(session, in join, DiagStage.Room, code, reason);
        }

        /// <summary>某拒绝分类的累计次数（Ops 观测；宿主公开面转发）。</summary>
        public int TicketRejections(JoinTicketRejection reason)
        {
            int i = (int)reason;
            return i >= 0 && i < _ticketRejections.Length ? _ticketRejections[i] : 0;
        }

        /// <summary>票据拒绝分类计数（同时进 Ops 周期行——越界分类并入 Miscellaneous）。</summary>
        private void CountTicketRejection(JoinTicketRejection reason)
        {
            int i = (int)reason;
            _ticketRejections[i >= 0 && i < _ticketRejections.Length ? i : 0]++;
            // 本地保留全分类，Ops 负责周期行使用的分类映射。
            _host.Ops.NoteTicketRejection(reason);
        }
    }
}
