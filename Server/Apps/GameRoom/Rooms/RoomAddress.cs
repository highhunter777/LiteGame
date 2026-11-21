using System;

namespace Server.Apps.GameRoom.Rooms
{
    // Reference identity distinguishes successive instances with the same room ID.
    internal sealed class RoomAddress
    {
        public RoomAddress(string roomId)
        {
            RoomId = roomId ?? throw new ArgumentNullException(nameof(roomId));
        }

        public string RoomId { get; }
    }
}
