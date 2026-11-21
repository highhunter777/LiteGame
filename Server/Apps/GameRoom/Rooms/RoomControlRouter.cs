using System;
using Server.Apps.GameRoom.Realtime;
using Server.Features.Realtime;

namespace Server.Apps.GameRoom.Rooms
{
    // The host owner serializes routing with room registration and removal.
    internal sealed class RoomControlRouter
    {
        private readonly RoomRegistry _registry;
        private readonly Action<RoomInstance> _wakeWorker;

        public RoomControlRouter(RoomRegistry registry, Action<RoomInstance> wakeWorker)
        {
            _registry = registry ?? throw new ArgumentNullException(nameof(registry));
            _wakeWorker = wakeWorker ?? throw new ArgumentNullException(nameof(wakeWorker));
        }

        public bool TryResolve(RoomAddress address, out RoomInstance room)
        {
            if (address != null && _registry.TryGetInstance(address.RoomId, out RoomInstance current)
                && ReferenceEquals(current.Address, address))
            {
                room = current;
                return true;
            }

            room = null;
            return false;
        }

        public ActorMailboxEnqueueResult CheckAdmission(RoomAddress address)
        {
            if (!TryResolve(address, out RoomInstance room) || room.Mailbox.IsClosed)
                return ActorMailboxEnqueueResult.Closed;

            return room.Mailbox.ControlCount >= room.Mailbox.ControlCapacity
                ? ActorMailboxEnqueueResult.RejectedFull
                : ActorMailboxEnqueueResult.Accepted;
        }

        public ActorMailboxEnqueueResult Post(RoomAddress address, in RoomControlEnvelope envelope)
        {
            if (!TryResolve(address, out RoomInstance room)) return ActorMailboxEnqueueResult.Closed;

            ValidateEnvelope(address, envelope);
            return WakeIfAccepted(room, room.Mailbox.EnqueueControl(envelope));
        }

        public ActorMailboxEnqueueResult Post(RoomAddress address, Func<RoomControlEnvelope> factory)
        {
            if (factory == null) throw new ArgumentNullException(nameof(factory));
            if (!TryResolve(address, out RoomInstance room)) return ActorMailboxEnqueueResult.Closed;

            return WakeIfAccepted(room, room.Mailbox.TryEnqueueControl(() =>
            {
                RoomControlEnvelope envelope = factory();
                ValidateEnvelope(address, envelope);
                return envelope;
            }));
        }

        public int DiscardForConnection(RoomAddress address, int connectionId)
        {
            return TryResolve(address, out RoomInstance room)
                ? room.Mailbox.DiscardControls(envelope => envelope.ConnectionId == connectionId)
                : 0;
        }

        private static void ValidateEnvelope(RoomAddress address, in RoomControlEnvelope envelope)
        {
            if (!string.Equals(address.RoomId, envelope.RoomId, StringComparison.Ordinal))
                throw new ArgumentException("Control envelope room ID must match the target address.", nameof(envelope));
        }

        private ActorMailboxEnqueueResult WakeIfAccepted(RoomInstance room, ActorMailboxEnqueueResult result)
        {
            if (result == ActorMailboxEnqueueResult.Accepted && room.WorkerExecution)
                _wakeWorker(room);
            return result;
        }
    }
}
