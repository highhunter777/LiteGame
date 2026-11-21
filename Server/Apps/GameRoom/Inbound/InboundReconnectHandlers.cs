using LiteSync.Protocol;
using Server.Features.Room.Hosting;
using Proto = LiteSync.Protocol.Proto;

namespace Server.Apps.GameRoom.Inbound
{
    internal sealed class InboundReconnectHandlers
    {
        private readonly IInboundReconnectHost _host;

        public InboundReconnectHandlers(IInboundReconnectHost host)
        {
            _host = host;
        }

        public void Handle(Session session, Proto.ReconnectRequest request, long now)
        {
            // 与 Join 共用 IP 入场限流；超限静默丢弃，不暴露票据状态。
            if (!_host.RateLimit.TryAcquireIpEntry(_host.Transport.GetRemoteAddress(session.ConnectionId), now))
                return;

            string rejection = _host.Rooms.Reconnect(session, request.OneTimeToken, now);
            if (rejection != null)
                _host.Diagnostics.SendToSession(session, PacketType.ReconnectResponse,
                    new Proto.ReconnectResponse { Ok = false, Reason = rejection }, reliable: true);
        }
    }
}
