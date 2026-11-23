using System;
using System.Collections.Generic;
using Google.Protobuf;
using LiteCodec.Input;
using LiteCodec.Snapshot;
using LiteGame.App.Contracts.BattleLifecycle;
using LiteProtocol.Proto;
using LiteSim.Combat.Config;
using LiteSim.Input;
using LiteSim.Map;
using LiteSim.Match;
using LiteSim.Simulation;
using LiteSim.Weapons;
using LiteSim.World;

namespace LiteGame.Dev.LocalTest
{
    internal sealed class LoopbackAuthority : IDisposable
    {
        private readonly SimWorldState _world = new SimWorldState();
        private readonly SimMapData _map = new SimMapData();
        private readonly CombatValues _values;
        private readonly WeaponTable _weapons;
        private readonly MatchTestRules _rules;
        private readonly long _localEntityId;
        private readonly SimInputFrame[] _input = new SimInputFrame[1];
        private readonly Queue<byte[]> _pendingInput = new Queue<byte[]>(SimConfig.MaxCatchUp);
        private readonly Queue<byte[]> _pendingSnapshots = new Queue<byte[]>(SimConfig.MaxCatchUp);
        private bool _disposed;

        public LoopbackAuthority(SimWorldState initialState, SimMapData map, in CombatValues values,
            WeaponTable weapons, LocalBattleRequest request, long localEntityId)
        {
            if (initialState == null) throw new ArgumentNullException(nameof(initialState));
            if (map == null) throw new ArgumentNullException(nameof(map));
            if (weapons == null) throw new ArgumentNullException(nameof(weapons));
            if (!initialState.TryResolve(localEntityId, out int localSlot) || !MatchSystem.IsPlayer(initialState, localSlot))
                throw new ArgumentException("The local entity must identify a player in the initial world.", nameof(localEntityId));

            initialState.CopyTo(_world);
            map.CopyTo(_map);
            _values = values;
            _weapons = CopyWeapons(weapons);
            _localEntityId = localEntityId;
            if (request.NoDeath || request.InfiniteAmmo)
                _rules = new MatchTestRules { NoDeath = request.NoDeath, InfiniteAmmo = request.InfiniteAmmo };
            _world.Match.GmFlags = _rules?.GmFlags ?? 0;
        }

        // The caller transfers exclusive ownership of newly serialized input bytes.
        public void EnqueueInput(byte[] bytes)
        {
            ThrowIfDisposed();
            if (bytes == null) throw new ArgumentNullException(nameof(bytes));
            if (_world.Match.Phase == SimMatchPhase.Finished)
                throw new InvalidOperationException("Cannot send input after the local match has finished.");
            if (_pendingInput.Count == SimConfig.MaxCatchUp)
                throw new InvalidOperationException("The local input queue is full.");
            _pendingInput.Enqueue(bytes);
        }

        // Called before prediction sends the next render frame's input.
        public void AdvancePendingInputs()
        {
            ThrowIfDisposed();
            if (_pendingInput.Count + _pendingSnapshots.Count > SimConfig.MaxCatchUp)
                throw new InvalidOperationException("Drain the pending local snapshots before advancing input.");

            while (_pendingInput.TryDequeue(out byte[] bytes))
            {
                InputMessage message = InputMessage.Parser.ParseFrom(bytes);
                int frame = _world.Frame + 1;
                if (message.Frame != frame || message.Frames.Count != _input.Length
                    || !InputPacker.TryGetFrame(message, frame, out SimInputFrame input)
                    || input.EntityId != _localEntityId)
                    throw new InvalidOperationException($"Expected input for local player {_localEntityId} at frame {frame}.");

                _input[0] = input;
                SimStep.Step(_world, _map, _input, _values, _weapons, rules: _rules);
                _world.Events.Clear();

                StateSnapshot snapshot = SnapshotCodec.PackFull(frame, _world, ackInput: frame);
                snapshot.PrivateState = SnapshotCodec.PackPrivate(_world, _localEntityId);
                _pendingSnapshots.Enqueue(snapshot.ToByteArray());
                if (_world.Match.Phase == SimMatchPhase.Finished)
                    _pendingInput.Clear();
            }
        }

        public bool TryTakeSnapshot(out byte[] bytes)
        {
            ThrowIfDisposed();
            return _pendingSnapshots.TryDequeue(out bytes);
        }

        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true;
            _pendingInput.Clear();
            _pendingSnapshots.Clear();
        }

        private void ThrowIfDisposed()
        {
            if (_disposed) throw new ObjectDisposedException(nameof(LoopbackAuthority));
        }

        private static WeaponTable CopyWeapons(WeaponTable source)
        {
            var copy = new WeaponTable();
            for (int id = 0; id < WeaponTable.MaxRows; id++)
            {
                if (!source.TryGet(id, out WeaponDef weapon)) continue;
                copy.SetRow(id, weapon.Damage, weapon.Rpm, weapon.MagazineSize, weapon.ReserveAmmo,
                    weapon.MaxReserveAmmo, weapon.ReloadFrames, weapon.Range, weapon.Spread,
                    weapon.Pellets, weapon.SwitchFrames, weapon.Automatic);
            }
            for (int slot = 0; slot < SimConfig.WeaponSlotsPerEntity; slot++)
            {
                if (source.TryGetSlotDefault(slot, out int id)) copy.SetSlotDefault(slot, id);
            }
            return copy;
        }
    }
}
