#if UNITY_EDITOR || DEVELOPMENT_BUILD || LITEFRAMEWORK_DEBUG
using System;
using LiteSim.Combat.Config;
using LiteSim.Map;
using LiteSim.Match;
using LiteSync.Replay;
using LiteSim.Weapon;
using LiteSim.World;

namespace LiteGame.Dev.RoomReplay
{
    public readonly struct ReplayRecordHeader
    {
        public readonly string BuildHash;
        public readonly int MapId;
        public readonly uint ConfigDigest;

        public ReplayRecordHeader(string buildHash, int mapId, uint configDigest)
        {
            BuildHash = buildHash ?? string.Empty;
            MapId = mapId;
            ConfigDigest = configDigest;
        }
    }

    public readonly struct ReplayValidationResult
    {
        public readonly bool Ok;
        public readonly string Reason;

        public ReplayValidationResult(bool ok, string reason)
        {
            Ok = ok;
            Reason = reason ?? string.Empty;
        }
    }

    /// <summary>房间回放开发入口：先校验记录身份（BuildHash/MapId/ConfigDigest），再委托既有 ReplaySession 重演，不复制房间步进。</summary>
    public sealed class RoomReplayEntry
    {
        private readonly string _expectedBuildHash;
        private readonly uint _expectedConfigDigest;

        public RoomReplayEntry(string expectedBuildHash, uint expectedConfigDigest)
        {
            _expectedBuildHash = expectedBuildHash ?? string.Empty;
            _expectedConfigDigest = expectedConfigDigest;
        }

        public ReplayValidationResult Validate(in ReplayRecordHeader header, Func<int, MapData> resolveMap)
        {
            if (string.IsNullOrEmpty(header.BuildHash) || !string.Equals(header.BuildHash, _expectedBuildHash, StringComparison.Ordinal))
                return new ReplayValidationResult(false, $"BuildHash mismatch: record={header.BuildHash}, current={_expectedBuildHash}");
            if (header.ConfigDigest != _expectedConfigDigest)
                return new ReplayValidationResult(false, $"ConfigDigest mismatch: record={header.ConfigDigest}, current={_expectedConfigDigest}");
            if (resolveMap == null || resolveMap(header.MapId) == null)
                return new ReplayValidationResult(false, $"MapId unavailable: {header.MapId}");
            return new ReplayValidationResult(true, string.Empty);
        }

        public ReplaySession CreateReplay(in ReplayRecordHeader header, WorldState state, in CombatConfig values,
            WeaponCatalog weapons, Func<int, MapData> resolveMap, int snapshotCapacity = 256, MatchTestRules rules = null)
        {
            ReplayValidationResult check = Validate(in header, resolveMap);
            if (!check.Ok) throw new InvalidOperationException(check.Reason);
            return new ReplaySession(state, resolveMap(header.MapId), in values, weapons, snapshotCapacity, rules);
        }
    }
}
#endif
