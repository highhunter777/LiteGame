using System;
using System.Collections.Generic;
using LiteSim.Pipeline;

namespace LiteSim.Match
{
    /// <summary>
    /// 组局/入口轴（三轴正交之一：入口 × 玩法模式 × 地图）。
    /// 0 = CustomRoom（默认向后兼容缺省值）。
    /// </summary>
    public enum EntryKind
    {
        CustomRoom = 0,
        Matchmaking = 1,
        TrainingRange = 2,
    }

    /// <summary>
    /// 玩法模式轴（三轴正交之一；0 保留为“未指定/按入口默认回落”）。
    /// </summary>
    public enum GameModeId
    {
        Deathmatch = 1,
        Training = 2,
    }

    /// <summary>
    /// 不可变玩法模式定义（两端共编单源：规则、组队上限、战绩归档与合法地图池）。
    /// </summary>
    public sealed class GameModeDef
    {
        public GameModeId Id { get; }
        public string Code { get; }
        public string DisplayNameKey { get; }
        public MatchRules Rules { get; }
        public int MinPlayers { get; }
        public int DefaultExpectedPlayers { get; }
        public int MaxPartySize { get; }
        public bool ArchivesRecord { get; }
        public bool AllowsBots { get; }
        public bool AllowsMatchmaking { get; }
        public bool AllowsCustomRoom { get; }
        public IReadOnlyList<int> AllowedMapIds { get; }

        public GameModeDef(
            GameModeId id,
            string code,
            string displayNameKey,
            MatchRules rules,
            int minPlayers,
            int defaultExpectedPlayers,
            int maxPartySize,
            bool archivesRecord,
            bool allowsBots,
            bool allowsMatchmaking,
            bool allowsCustomRoom,
            IReadOnlyList<int> allowedMapIds)
        {
            if (string.IsNullOrWhiteSpace(code)) throw new ArgumentException("Mode code required.", nameof(code));
            if (allowedMapIds == null || allowedMapIds.Count == 0)
                throw new ArgumentException("ModeMapPool must contain at least one map.", nameof(allowedMapIds));
            if (minPlayers < 1) throw new ArgumentOutOfRangeException(nameof(minPlayers));
            if (defaultExpectedPlayers < minPlayers) throw new ArgumentOutOfRangeException(nameof(defaultExpectedPlayers));
            if (maxPartySize < 1) throw new ArgumentOutOfRangeException(nameof(maxPartySize));

            Id = id;
            Code = code;
            DisplayNameKey = displayNameKey ?? string.Empty;
            Rules = rules;
            MinPlayers = minPlayers;
            DefaultExpectedPlayers = defaultExpectedPlayers;
            MaxPartySize = maxPartySize;
            ArchivesRecord = archivesRecord;
            AllowsBots = allowsBots;
            AllowsMatchmaking = allowsMatchmaking;
            AllowsCustomRoom = allowsCustomRoom;
            AllowedMapIds = allowedMapIds;
        }

        public int DefaultMapId => AllowedMapIds[0];

        public ModePolicy Policy => ModePolicies.Get(Id);

        public bool AllowsMap(int mapId)
        {
            for (int i = 0; i < AllowedMapIds.Count; i++)
            {
                if (AllowedMapIds[i] == mapId) return true;
            }
            return false;
        }
    }

    /// <summary>
    /// 玩法模式与合法地图池单源目录（只读不可变，无任何静态可变状态）。
    /// </summary>
    public static class GameModeCatalog
    {
        /// <summary>默认地图行键（arena01 = 1）。</summary>
        public const int DefaultMapId = 1;

        /// <summary>联机入口缺省模式（个人死斗 FFA）。</summary>
        public const GameModeId DefaultOnlineModeId = GameModeId.Deathmatch;

        private static readonly int[] DefaultArenaMapPool = new[] { DefaultMapId };

        /// <summary>个人死斗（FFA）：20 杀 / 180 秒，计结算与战绩，开放自定义与匹配队列。</summary>
        public static readonly GameModeDef Deathmatch = new GameModeDef(
            id: GameModeId.Deathmatch,
            code: "deathmatch",
            displayNameKey: "UI.Mode.Deathmatch",
            rules: MatchRules.Default,
            minPlayers: 1,
            defaultExpectedPlayers: 4,
            maxPartySize: 4,
            archivesRecord: true,
            allowsBots: false,
            allowsMatchmaking: true,
            allowsCustomRoom: true,
            allowedMapIds: DefaultArenaMapPool);

        /// <summary>单人靶场（Training）：不限时、不计结算与战绩、允许训练面板与 Bot。</summary>
        public static readonly GameModeDef Training = new GameModeDef(
            id: GameModeId.Training,
            code: "training",
            displayNameKey: "UI.Mode.Training",
            rules: new MatchRules(
                durationFrames: 0,
                killLimit: 0,
                respawnDelayFrames: SimConstants.TickRate,
                spawnProtectionFrames: 0),
            minPlayers: 1,
            defaultExpectedPlayers: 1,
            maxPartySize: 1,
            archivesRecord: false,
            allowsBots: true,
            allowsMatchmaking: false,
            allowsCustomRoom: false,
            allowedMapIds: DefaultArenaMapPool);

        public static readonly IReadOnlyList<GameModeDef> All = new[] { Deathmatch, Training };

        public static bool TryGet(GameModeId id, out GameModeDef definition)
        {
            switch (id)
            {
                case GameModeId.Deathmatch:
                    definition = Deathmatch;
                    return true;
                case GameModeId.Training:
                    definition = Training;
                    return true;
                default:
                    definition = null;
                    return false;
            }
        }

        public static bool TryGet(int rawModeId, out GameModeDef definition)
            => TryGet((GameModeId)rawModeId, out definition);

        /// <summary>0 = 回落默认联机模式（Deathmatch）；非 0 必须是已登记模式。</summary>
        public static bool TryResolveOnlineOrDefault(int rawModeId, out GameModeDef definition)
        {
            if (rawModeId == 0)
            {
                definition = Deathmatch;
                return true;
            }
            return TryGet(rawModeId, out definition);
        }

        public static bool IsMapAllowed(GameModeId modeId, int mapId)
            => TryGet(modeId, out var def) && def.AllowsMap(mapId);

        public static bool IsEntryKindDefined(int rawEntryKind)
            => rawEntryKind >= (int)EntryKind.CustomRoom && rawEntryKind <= (int)EntryKind.TrainingRange;
    }
}
