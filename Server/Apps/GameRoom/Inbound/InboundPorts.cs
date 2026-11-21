using Google.Protobuf;
using LiteSync.Protocol;
using LiteNet.Transport;
using Server.Features.Room.Hosting;
using Server.Apps.GameRoom.Access;
using Server.Apps.GameRoom.Monitor;
using Server.Apps.GameRoom.Rooms;
using Proto = LiteSync.Protocol.Proto;

namespace Server.Apps.GameRoom.Inbound
{
    /// <summary>包边界检查、会话查找和分发所需端口。</summary>
    internal interface IInboundCoreHost
    {
        /// <summary>进入一包处理：刷新宿主单调时钟并返回本跳毫秒。</summary>
        long BeginInbound();

        int MaxInboundPacketBytes { get; }

        SessionManager Sessions { get; }

        RateLimiter RateLimit { get; }

        Ops Ops { get; }

        IRoomGateway Rooms { get; }

        IInboundDiagnostics Diagnostics { get; }
    }

    /// <summary>Join 处理器依赖的宿主面。</summary>
    internal interface IInboundJoinHost
    {
        JoinAdmissionGate Admission { get; }

        Ops Ops { get; }

        bool Draining { get; }

        IRoomGateway Rooms { get; }

        IInboundDiagnostics Diagnostics { get; }
    }

    /// <summary>重连处理器依赖的宿主面。</summary>
    internal interface IInboundReconnectHost
    {
        IRoomTransport Transport { get; }

        RateLimiter RateLimit { get; }

        IRoomGateway Rooms { get; }

        IInboundDiagnostics Diagnostics { get; }
    }

    /// <summary>入站诊断与发送出口。</summary>
    internal interface IInboundDiagnostics
    {
        void SendToSession(Session session, PacketType type, IMessage message, bool reliable);

        void RejectJoin(Session session, in Proto.JoinRequest join, string stage, string code, string reason);

        /// <summary>和解上报（现场包用；房间号可空，空则忽略）。</summary>
        void NoteMismatch(string roomId, int frame);
    }
}
