using System;
using Server.Features.Room.Hosting;
using Server.Features.Room.Kernel;

namespace Server.Apps.GameRoom.Rooms
{
    /// <summary>
    /// Value-only view of one room at an owner boundary. Cross-thread publication and reads
    /// must use the same synchronization mechanism; a plain struct assignment is not atomic.
    /// </summary>
    public readonly struct RoomObservation
    {
        private readonly uint _kickableSeats;

        public MatchPhase Phase { get; }
        public bool Closed => MatchStateMachine.IsTerminal(Phase);
        public bool Started => MatchStateMachine.IsRunning(Phase);
        public int AllocatedSeats { get; }
        public bool HasOwner { get; }
        public int ExpectedPlayers { get; }
        public int MapId { get; }
        public int Frame { get; }
        public long StepsCount { get; }

        public long SnapshotSent { get; }
        public long SnapshotFullSent { get; }
        public int LastDeltaCount { get; }
        public int LastSnapshotBytes { get; }
        public long SnapshotDropped { get; }
        public long BackpressureThrottled { get; }

        public long AcceptedInputs { get; }
        public long DroppedDuplicateFrame { get; }
        public long DroppedOutOfRange { get; }
        public long DroppedStaleFrame { get; }
        public long DroppedAckSnapshot { get; }
        public long DroppedIllegalButtons { get; }

        public long FireInputsProcessed { get; }
        public long LagCompensated { get; }
        public long LagCompDegraded { get; }

        public long EventsSent { get; }
        public int LastEventBatchCount { get; }
        public int LastEventBatchBytes { get; }
        public long EventsTrimmed { get; }
        public long EventsSkipped { get; }

        internal bool HasKickableSeat(int playerId) =>
            playerId >= 0 && playerId < PendingInputRing.MaxPlayerCapacity &&
            (_kickableSeats & (1u << playerId)) != 0;

        private RoomObservation(RoomRuntime runtime, SnapshotPipeline pipeline, CombatEventPipeline events)
        {
            int expectedPlayers = runtime.ExpectedPlayers;
            bool hasOwner = false;
            uint kickableSeats = 0;
            for (int playerId = 0; playerId < expectedPlayers; playerId++)
            {
                PlayerSession seat = runtime.SeatOf(playerId);
                if (seat == null) continue;

                hasOwner |= seat.IsOwner;
                if (playerId < PendingInputRing.MaxPlayerCapacity && seat.Phase != SeatPhase.Disconnected)
                    kickableSeats |= 1u << playerId;
            }

            Phase = runtime.Phase;
            AllocatedSeats = runtime.AllocatedSeats;
            HasOwner = hasOwner;
            _kickableSeats = kickableSeats;
            ExpectedPlayers = expectedPlayers;
            MapId = runtime.MapId;
            Frame = runtime.AuthSim.Frame;
            StepsCount = runtime.StepsCount;

            SnapshotSent = pipeline.SnapshotSent;
            SnapshotFullSent = pipeline.SnapshotFullSent;
            LastDeltaCount = pipeline.Encoder.LastDeltaCount;
            LastSnapshotBytes = pipeline.LastSnapshotBytes;
            SnapshotDropped = pipeline.SnapshotDropped;
            BackpressureThrottled = pipeline.BackpressureThrottled;

            InputGate gate = runtime.Gate;
            AcceptedInputs = gate.AcceptedCount;
            DroppedDuplicateFrame = gate.DroppedDuplicateFrame;
            DroppedOutOfRange = gate.DroppedOutOfRange;
            DroppedStaleFrame = gate.DroppedStaleFrame;
            DroppedAckSnapshot = gate.DroppedAckSnapshot;
            DroppedIllegalButtons = gate.DroppedIllegalButtons;

            FireInputsProcessed = runtime.FireInputsProcessed;
            LagCompensated = runtime.LagComp.CompensatedCount;
            LagCompDegraded = runtime.LagComp.DegradedCount;

            EventsSent = events?.Sent ?? 0;
            LastEventBatchCount = events?.LastBatchCount ?? 0;
            LastEventBatchBytes = events?.LastBatchBytes ?? 0;
            EventsTrimmed = events?.Trimmed ?? 0;
            EventsSkipped = events?.Skipped ?? 0;
        }

        /// <summary>Call only on the room owner with that room's sources. Null events means zero event metrics.</summary>
        internal static RoomObservation Capture(RoomRuntime runtime, SnapshotPipeline pipeline,
            CombatEventPipeline events)
        {
            if (runtime == null) throw new ArgumentNullException(nameof(runtime));
            if (pipeline == null) throw new ArgumentNullException(nameof(pipeline));
            return new RoomObservation(runtime, pipeline, events);
        }
    }
}
