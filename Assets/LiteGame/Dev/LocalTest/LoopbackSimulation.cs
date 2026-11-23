using LiteGame.Battle.Session.Local.Logic.Contracts;
using LiteGame.Battle.Simulation.Prediction.Logic;
using System;
using Google.Protobuf;
using LiteCodec.Input;
using LiteCodec.Snapshot;
using LiteGame.App.Contracts.BattleLifecycle;
using LiteProtocol.Proto;
using LiteSim.Combat.Config;
using LiteSim.Input;
using LiteSim.Map;
using LiteSim.Match;
using LiteSim.Weapons;
using LiteSim.World;

namespace LiteGame.Dev.LocalTest
{
    internal sealed class LoopbackSimulation : ILocalBattleSimulation
    {
        private readonly LoopbackAuthority _authority;
        private readonly RollbackSim _prediction;
        private readonly SimWorldState _authorityMirror = new SimWorldState();
        private readonly SimInputFrame[] _input = new SimInputFrame[1];
        private readonly long _localEntityId;
        private Action<SimWorldState> _onFrame;
        private int _lastSentFrame;
        private bool _disposed;

        public LoopbackSimulation(SimWorldState initialState, SimMapData map, in CombatValues values,
            WeaponTable weapons, LocalBattleRequest request, long localEntityId)
        {
            _authority = new LoopbackAuthority(initialState, map, values, weapons, request, localEntityId);
            MatchTestRules rules = null;
            if (request.NoDeath || request.InfiniteAmmo)
                rules = new MatchTestRules { NoDeath = request.NoDeath, InfiniteAmmo = request.InfiniteAmmo };
            initialState.Match.GmFlags = rules?.GmFlags ?? 0;
            _authorityMirror.Frame = initialState.Frame;
            _localEntityId = localEntityId;
            _lastSentFrame = initialState.Frame;
            _input[0].EntityId = localEntityId;
            _prediction = new RollbackSim(initialState, map, _input, values, weapons, rules, resolveCombat: false);
            _prediction.OnFrameEvents += OnPredictedFrame;
        }

        public SimWorldState State => _prediction.State;
        public bool HasEnded => _authorityMirror.Match.Phase == SimMatchPhase.Finished;

        public void Tick(float deltaSeconds, in SimInputFrame intent, Action<SimWorldState> onFrame)
        {
            if (_disposed) throw new ObjectDisposedException(nameof(LoopbackSimulation));
            if (onFrame == null) throw new ArgumentNullException(nameof(onFrame));
            if (_onFrame != null) throw new InvalidOperationException("Cannot reenter the local simulation tick.");

            // Only inputs submitted by earlier render ticks can reach the authority here.
            _authority.AdvancePendingInputs();
            ApplyLatestSnapshot();
            if (HasEnded) return;

            int steps = _prediction.PeekSteps(deltaSeconds);
            SimInputFrame local = intent;
            local.EntityId = _localEntityId;
            for (int step = 1; step <= steps; step++)
            {
                _input[0] = local;
                _prediction.OnRealInput(State.Frame + step, _input);
                local.Buttons &= ~SimInputFrame.DiscreteIntentButtons;
                local.ActionSeq = 0;
            }

            _onFrame = onFrame;
            try { _prediction.Tick(deltaSeconds); }
            finally { _onFrame = null; }
        }

        private void ApplyLatestSnapshot()
        {
            byte[] latest = null;
            while (_authority.TryTakeSnapshot(out byte[] bytes)) latest = bytes;
            if (latest == null) return;

            StateSnapshot snapshot = StateSnapshot.Parser.ParseFrom(latest);
            // The wire snapshot leaves RNG local. Preserve its value at the correction frame.
            if (!_prediction.Ring.TryRestore(snapshot.Frame, _authorityMirror))
                _authorityMirror.RngState = State.RngState;
            SnapshotReassembler.Apply(snapshot, _authorityMirror, out uint checksum);
            if (!_prediction.OnAuthoritativeSnapshot(snapshot.Frame, _authorityMirror, checksum))
                SnapshotReassembler.OverlayPrivateAndMatch(snapshot, State);
        }

        private void OnPredictedFrame(SimWorldState state)
        {
            int frame = state.Frame;
            if (frame <= _lastSentFrame) return;
            if (!_prediction.TryGetExecutedInput(frame, _localEntityId, out _input[0]))
                throw new InvalidOperationException($"Missing local input for predicted frame {frame}.");

            InputMessage message = InputPacker.Pack(frame, _input, _authorityMirror.Frame, _authorityMirror.Frame);
            _authority.EnqueueInput(message.ToByteArray());
            _lastSentFrame = frame;
            _onFrame(state);
        }

        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true;
            _prediction.OnFrameEvents -= OnPredictedFrame;
            _authority.Dispose();
        }
    }
}
