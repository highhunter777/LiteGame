using System;
using System.Collections.Generic;
using Server.Apps.GameRoom.Monitor;

namespace Server.Apps.GameRoom.Rooms
{
    // HTTP admission captures the address; the host loop forwards to that room only.
    internal sealed class RoomOperatorQueue
    {
        internal enum Admission { Accepted, Full, Closed }

        private readonly object _gate = new object();
        private readonly int _capacity;
        private readonly List<(GMAction Action, RoomAddress Address)> _items =
            new List<(GMAction Action, RoomAddress Address)>();
        private int _inFlight;
        private bool _closed;

        public RoomOperatorQueue(int capacity)
        {
            if (capacity <= 0) throw new ArgumentOutOfRangeException(nameof(capacity));
            _capacity = capacity;
        }

        public bool IsClosed
        {
            get { lock (_gate) return _closed; }
        }

        public int Pending
        {
            get { lock (_gate) return _items.Count; }
        }

        public int Outstanding
        {
            get { lock (_gate) return OutstandingLocked; }
        }

        private int OutstandingLocked => _items.Count + _inFlight;

        public Admission TryEnqueue(in GMAction action, RoomAddress address)
        {
            lock (_gate)
            {
                if (_closed) return Admission.Closed;
                if (OutstandingLocked >= _capacity) return Admission.Full;
                _items.Add((action, address));
                return Admission.Accepted;
            }
        }

        // Taking a batch transfers ownership; the consumer releases its slots with FinishBatch.
        public (GMAction Action, RoomAddress Address)[] TakeAll()
        {
            lock (_gate)
            {
                if (_items.Count == 0) return Array.Empty<(GMAction, RoomAddress)>();
                var taken = _items.ToArray();
                _inFlight += taken.Length;
                _items.Clear();
                return taken;
            }
        }

        public void FinishBatch(int count)
        {
            lock (_gate)
            {
                if (count < 0 || count > _inFlight) throw new ArgumentOutOfRangeException(nameof(count));
                _inFlight -= count;
            }
        }

        public int Complete(bool discardPending = false)
        {
            lock (_gate)
            {
                _closed = true;
                if (!discardPending) return 0;
                int discarded = _items.Count;
                _items.Clear();
                return discarded;
            }
        }
    }
}
