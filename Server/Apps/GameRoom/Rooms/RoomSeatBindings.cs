using System;
using Server.Features.Room.Hosting;
using Server.Features.Room.Kernel;

namespace Server.Apps.GameRoom.Rooms
{
    // These bindings belong to the host; they do not change the Worker's authoritative seats.
    internal static class RoomSeatBindings
    {
        public static void Admit(RoomInstance room, int playerId, Session session)
        {
            session.JoinPending = false;
            Bind(room, playerId, session);
        }

        public static void Rebind(RoomInstance room, int playerId, Session session)
        {
            // The new connection inherits the seat identity used by settlement, even after the old connection leaves the session table.
            Session previous = room.Seats[playerId];
            session.Principal = previous?.Principal;
            session.BuildHash = previous?.BuildHash;
            Bind(room, playerId, session);
        }

        public static void Release(RoomInstance room, int playerId)
        {
            Session session = room.Seats[playerId];
            room.Seats[playerId] = null;
            if (session == null) return;
            if (string.Equals(session.RoomId, room.RoomId, StringComparison.Ordinal)) session.RoomId = null;
            if (session.PlayerId != playerId) return;
            session.PlayerId = -1;
            session.Principal = null;
            session.BuildHash = null;
        }

        /// <summary>
        /// 席位账号映射（《上云测试》裁决点① "结算载荷补 SeatAccountIds"）：与 <see cref="MatchResultSummary.Players"/> **同序等长**（按席位 playerId 查会话。）。
        /// </summary>
        public static string[] BuildAccountIds(RoomInstance room, MatchResultSummary summary)
        {
            Server.Features.Room.Kernel.PlayerMatchResult[] players = summary.Players;
            var ids = new string[players.Length];
            for (int i = 0; i < players.Length; i++)
            {
                int playerId = players[i].PlayerId;
                Session seat = null;
                if (room != null && playerId >= 0 && playerId < room.Seats.Length)
                    seat = room.Seats[playerId];
                ids[i] = seat?.Principal?.AccountId ?? string.Empty;
            }
            return ids;
        }

        private static void Bind(RoomInstance room, int playerId, Session session)
        {
            session.PlayerId = playerId;
            session.RoomId = room.RoomId;
            room.Seats[playerId] = session;
        }
    }
}
