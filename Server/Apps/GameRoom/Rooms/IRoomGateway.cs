using Server.Features.Room.Hosting;
using Server.Features.Room.Kernel;

namespace Server.Apps.GameRoom.Rooms
{
    internal enum RoomJoinResult
    {
        Accepted,
        RoomUnavailable,
        MapMismatch,
        ControlQueueFull,
        ControlQueueUnavailable
    }

    /// <summary>宿主线程的房间入口；不向入站处理器暴露房间实例、Runtime 或队列。</summary>
    internal interface IRoomGateway
    {
        int RoomCount { get; }

        int MaxRooms { get; }

        RoomJoinResult Join(Session session, string roomId, JoinPrincipal principal, string buildHash, out int roomMapId);

        /// <summary>直投路径在解包前记 ACK；入盒路径由消费方记 ACK。</summary>
        void ObserveInputAck(Session session, int ackFrame);

        void SubmitInput(Session session, in ClientInputBatch input);

        void RestoreComplete(Session session);

        void Leave(Session session);

        void StartMatch(Session session);

        /// <summary>返回拒绝原因；null 表示已在宿主完成响应或已交归属 Worker。</summary>
        string Reconnect(Session session, string oneTimeToken, long now);
    }
}
