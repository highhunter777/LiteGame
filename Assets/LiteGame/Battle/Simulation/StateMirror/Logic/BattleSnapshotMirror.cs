using System;
using LiteCodec.Snapshot;
using LiteGame.Battle.Session.Logic.Contracts;
using LiteGame.Battle.Simulation.Prediction.Logic;
using LiteSim.Pipeline;
using LiteSim.World;

namespace LiteGame.Battle.Simulation.StateMirror.Logic
{
    /// <summary>
    /// 权威快照镜像：零分配二进制字段差分重建 + 和解判定 + 视图插值源推进。
    /// </summary>
    internal sealed class BattleSnapshotMirror
    {
        private WorldState _state;
        private readonly BinarySnapshotDecoder _decoder = new BinarySnapshotDecoder();
        private readonly WorldSnapshot[] _viewSnapshots = new WorldSnapshot[16];
        private int _viewSnapWrite;
        private readonly int[] _slotBuf = new int[SimConstants.MaxEntities];
        private readonly uint[] _slotChecksumBuf = new uint[SimConstants.MaxEntities];

        public WorldState State => _state;

        /// <summary>应用一份紧凑二进制快照：镜像重建 → 和解（checksum 比对/覆盖/重放）。</summary>
        public bool ApplyAndReconcile(RollbackSim sim, ArraySegment<byte> packet, long localEntityId, out BinarySnapshotHeader header)
        {
            _state = _state ?? new WorldState();
            if (!_decoder.TryDecodeAndApply(packet, _state, out header, _slotBuf, _slotChecksumBuf, out int count))
                return false;

            if (Reconcile(sim, in header, count)) return true;
            BinarySnapshotCodec.CopyPrivateAndMatch(_state, sim.State, localEntityId);
            return false;
        }

        private bool Reconcile(RollbackSim sim, in BinarySnapshotHeader header, int count)
        {
            if (header.IsFull)
                return sim.OnAuthoritativeSnapshot(header.Frame, _state, header.Checksum);

            var info = new ReconcileFrameInfo(isFull: false, fullChecksum: 0u,
                visibleChecksum: header.Checksum, matchChecksum: header.MatchChecksum,
                slotCount: count, slots: _slotBuf, slotChecksums: _slotChecksumBuf);
            return sim.OnAuthoritativeSnapshot(header.Frame, _state, in info);
        }

        /// <summary>重连恢复：权威全量二进制快照重建镜像 → 和解到该帧。</summary>
        public bool ApplyReconnect(RollbackSim sim, ArraySegment<byte> packet)
        {
            _state = _state ?? new WorldState();
            _decoder.Reset();
            if (!_decoder.TryDecodeAndApply(packet, _state, out var header, _slotBuf, _slotChecksumBuf, out _))
                return false;
            sim?.OnAuthoritativeSnapshot(header.Frame, _state, header.Checksum);
            return true;
        }

        public void PushToView(IBattleView view)
        {
            if (view == null || _state == null) return;

            var snap = _viewSnapshots[_viewSnapWrite];
            if (snap == null)
            {
                snap = new WorldSnapshot();
                _viewSnapshots[_viewSnapWrite] = snap;
            }
            snap.CaptureFull(_state);
            _viewSnapWrite = (_viewSnapWrite + 1) % _viewSnapshots.Length;

            view.OnAuthoritativeSnapshot(snap);
        }

        public void Reset()
        {
            _state = null;
            _decoder.Reset();
        }
    }
}
