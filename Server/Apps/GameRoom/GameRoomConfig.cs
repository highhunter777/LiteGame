using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using System.Text.Json;
using LiteSim;
using LiteProtocol;
using LiteSim.World.Aoi;
using Server.Features.Room.Hosting;
using Server.Features.Room.Kernel;
using Server.Features.Diagnostics;
using Server.Apps.GameRoom.Monitor;
using Server.Apps.GameRoom.Rooms.Admission;

namespace Server.Apps.GameRoom
{
    /// <summary>Lobby 注册分区配置。</summary>
    public sealed class LobbySettings
    {
        public static readonly LobbySettings Empty = new LobbySettings(string.Empty, string.Empty, string.Empty, 10_000);

        public readonly string Url;
        public readonly string InstanceId;
        public readonly string AdvertiseHost;
        public readonly long HeartbeatIntervalMs;

        public bool Enabled => !string.IsNullOrEmpty(Url);

        private LobbySettings(string url, string instanceId, string advertiseHost, long heartbeatIntervalMs)
        {
            Url = url ?? string.Empty;
            InstanceId = instanceId ?? string.Empty;
            AdvertiseHost = advertiseHost ?? string.Empty;
            HeartbeatIntervalMs = heartbeatIntervalMs;
        }

        internal static LobbySettings Parse(JsonElement root, string sourcePath)
        {
            if (!root.TryGetProperty("lobby", out JsonElement lobbyEl)) return Empty;
            if (lobbyEl.ValueKind != JsonValueKind.Object)
                throw new InvalidDataException($"lobby 分区必须是对象：{sourcePath}");

            string url = GameRoomConfig.OptionalString(lobbyEl, "url") ?? string.Empty;
            if (string.IsNullOrEmpty(url))
            {
                if (lobbyEl.TryGetProperty("instance_id", out _)
                    || lobbyEl.TryGetProperty("advertise_host", out _)
                    || lobbyEl.TryGetProperty("heartbeat_interval_ms", out _))
                {
                    throw new InvalidDataException($"lobby.url 为空时不应配置 lobby 其余字段（半段配置）：{sourcePath}");
                }
                return Empty;
            }

            if (!Uri.TryCreate(url, UriKind.Absolute, out Uri lobbyUri)
                || (lobbyUri.Scheme != Uri.UriSchemeHttp && lobbyUri.Scheme != Uri.UriSchemeHttps))
                throw new InvalidDataException($"lobby.url 必须是绝对 http/https URL：{sourcePath}");

            string instanceId = GameRoomConfig.OptionalString(lobbyEl, "instance_id") ?? string.Empty;
            if (string.IsNullOrWhiteSpace(instanceId) || Encoding.UTF8.GetByteCount(instanceId) > 64)
                throw new InvalidDataException($"lobby.url 配置时 lobby.instance_id 必填且不超过 64 UTF-8 字节：{sourcePath}");

            string advertiseHost = GameRoomConfig.OptionalString(lobbyEl, "advertise_host") ?? string.Empty;
            if (string.IsNullOrWhiteSpace(advertiseHost) || Encoding.UTF8.GetByteCount(advertiseHost) > 128)
                throw new InvalidDataException($"lobby.url 配置时 lobby.advertise_host 必填（客户端可达地址的 host，端口用实际监听端口）：{sourcePath}");

            long heartbeatMs = GameRoomConfig.OptionalLong(lobbyEl, "heartbeat_interval_ms", 10_000);
            if (heartbeatMs < 1_000 || heartbeatMs > 300_000)
                throw new InvalidDataException($"lobby.heartbeat_interval_ms 越界（允许 1000..300000）：{heartbeatMs}：{sourcePath}");

            return new LobbySettings(url, instanceId, advertiseHost, heartbeatMs);
        }
    }

    /// <summary>结算提交管道分区配置。</summary>
    public sealed class SettlementSettings
    {
        public static readonly SettlementSettings Empty = new SettlementSettings(string.Empty, 5_000, 60_000, 5_000);

        public readonly string SubmitUrl;
        public readonly long IntervalMs;
        public readonly long MaxBackoffMs;
        public readonly long TimeoutMs;

        public bool Enabled => !string.IsNullOrEmpty(SubmitUrl);

        private SettlementSettings(string submitUrl, long intervalMs, long maxBackoffMs, long timeoutMs)
        {
            SubmitUrl = submitUrl ?? string.Empty;
            IntervalMs = intervalMs;
            MaxBackoffMs = maxBackoffMs;
            TimeoutMs = timeoutMs;
        }

        internal static SettlementSettings Parse(JsonElement root, string sourcePath)
        {
            if (!root.TryGetProperty("settlement", out JsonElement settlementEl)) return Empty;
            if (settlementEl.ValueKind != JsonValueKind.Object)
                throw new InvalidDataException($"settlement 分区必须是对象：{sourcePath}");

            string submitUrl = GameRoomConfig.OptionalString(settlementEl, "submit_url") ?? string.Empty;
            if (string.IsNullOrEmpty(submitUrl))
            {
                if (settlementEl.TryGetProperty("submit_interval_ms", out _)
                    || settlementEl.TryGetProperty("submit_max_backoff_ms", out _)
                    || settlementEl.TryGetProperty("submit_timeout_ms", out _))
                {
                    throw new InvalidDataException($"settlement.submit_url 为空时不应配置 settlement 其余字段（半段配置）：{sourcePath}");
                }
                return Empty;
            }

            if (!Uri.TryCreate(submitUrl, UriKind.Absolute, out Uri settlementUri)
                || (settlementUri.Scheme != Uri.UriSchemeHttp && settlementUri.Scheme != Uri.UriSchemeHttps))
                throw new InvalidDataException($"settlement.submit_url 必须是绝对 http/https URL：{sourcePath}");

            long intervalMs = GameRoomConfig.OptionalLong(settlementEl, "submit_interval_ms", 5_000);
            if (intervalMs < 1_000 || intervalMs > 300_000)
                throw new InvalidDataException($"settlement.submit_interval_ms 越界（允许 1000..300000）：{intervalMs}：{sourcePath}");

            long maxBackoffMs = GameRoomConfig.OptionalLong(settlementEl, "submit_max_backoff_ms", 60_000);
            if (maxBackoffMs < intervalMs || maxBackoffMs > 600_000)
                throw new InvalidDataException($"settlement.submit_max_backoff_ms 越界（允许 {intervalMs}..600000）：{maxBackoffMs}：{sourcePath}");

            long timeoutMs = GameRoomConfig.OptionalLong(settlementEl, "submit_timeout_ms", 5_000);
            if (timeoutMs < 500 || timeoutMs > 60_000)
                throw new InvalidDataException($"settlement.submit_timeout_ms 越界（允许 500..60000）：{timeoutMs}：{sourcePath}");

            return new SettlementSettings(submitUrl, intervalMs, maxBackoffMs, timeoutMs);
        }
    }

    /// <summary>
    /// 房间服务器配置源（端口、Worker 数、房间容量、tick/snapshot 频率、队列上限与安全策略范围校验）。
    /// </summary>
    public sealed class GameRoomConfig
    {
        public const string DefaultTemplateId = "default";

        private readonly Dictionary<string, RoomTemplate> _rooms;
        private readonly string _defaultTemplateId;
        private int _port;

        public int Port
        {
            get { return _port; }
        }

        public void OverridePort(int port)
        {
            if (port < 0 || port > 65535)
                throw new ArgumentOutOfRangeException(nameof(port), port, "端口越界（允许 0..65535；0 = 系统分配）");
            _port = port;
        }

        public readonly int MaxRooms;
        public readonly int MetricsPort;
        public readonly int GMPort;
        public readonly string GMBind;
        public readonly int MaxExpectedPlayers;
        public readonly string Audience;
        public readonly int WorkerCount;
        public readonly int MailboxCapacity;
        public readonly string SettlementJournalPath;
        public readonly int SettlementOutboxCapacity;
        public readonly RateLimitSettings RateLimit;
        public readonly LobbySettings Lobby;
        public readonly SettlementSettings Settlement;
        public readonly HostTuning HostTuning;
        public readonly RoomDiagnosticsOptions Diagnostics;

        private readonly string _sourcePath;

        private GameRoomConfig(string sourcePath, int port, int maxRooms, string audience,
            Dictionary<string, RoomTemplate> rooms, string defaultTemplateId,
            int workerCount, int mailboxCapacity,
            string settlementJournalPath, int settlementOutboxCapacity, RateLimitSettings rateLimit,
            LobbySettings lobby, SettlementSettings settlement,
            HostTuning hostTuning, int metricsPort, int gmPort, string gmBind,
            RoomDiagnosticsOptions diagnostics)
        {
            _sourcePath = sourcePath;
            _port = port;
            MaxRooms = maxRooms;
            MetricsPort = metricsPort;
            GMPort = gmPort;
            GMBind = string.IsNullOrWhiteSpace(gmBind) ? "127.0.0.1" : gmBind;
            Audience = audience ?? string.Empty;
            WorkerCount = workerCount;
            MailboxCapacity = mailboxCapacity;
            _rooms = rooms;
            _defaultTemplateId = defaultTemplateId;
            SettlementJournalPath = settlementJournalPath;
            SettlementOutboxCapacity = settlementOutboxCapacity;
            RateLimit = rateLimit ?? RateLimitSettings.Default;
            Lobby = lobby ?? LobbySettings.Empty;
            Settlement = settlement ?? SettlementSettings.Empty;
            HostTuning = hostTuning ?? HostTuning.Default;
            Diagnostics = diagnostics ?? RoomDiagnosticsOptions.Disabled;

            int widest = 0;
            foreach (RoomTemplate t in rooms.Values)
                if (t.ExpectedPlayers > widest) widest = t.ExpectedPlayers;
            MaxExpectedPlayers = widest;
        }

        public string SourcePath => _sourcePath;
        public IReadOnlyCollection<string> TemplateIds => _rooms.Keys;

        public RoomConfig BuildRoomConfig(string templateId, string roomId, int requestedMapId = 0,
            int requestedExpectedPlayers = 0)
        {
            if (string.IsNullOrEmpty(roomId))
                throw new ArgumentException("roomId 不能为空（房间号是路由键）", nameof(roomId));

            string id = string.IsNullOrEmpty(templateId) ? _defaultTemplateId : templateId;
            if (!_rooms.TryGetValue(id, out RoomTemplate t))
                throw new InvalidOperationException(
                    $"房间模板不存在：{id}（可用：{string.Join(",", _rooms.Keys)}）——配置：{_sourcePath}");

            if (requestedMapId < 0)
                throw new ArgumentOutOfRangeException(nameof(requestedMapId), requestedMapId, "请求地图行键不可为负");
            if (t.MapId > 0 && requestedMapId > 0 && t.MapId != requestedMapId)
                throw new InvalidOperationException(
                    $"模板 {id} 固定 map_id={t.MapId}，票据请求 map_id={requestedMapId}——地图策略冲突，拒绝建房");

            if (requestedExpectedPlayers < 0
                || requestedExpectedPlayers > Server.Features.Room.Kernel.PendingInputRing.MaxPlayerCapacity)
                throw new InvalidOperationException(
                    $"请求期望人数越界：{requestedExpectedPlayers}（允许 0（未指定）或 1.."
                    + Server.Features.Room.Kernel.PendingInputRing.MaxPlayerCapacity + "）——拒绝建房");

            return new RoomConfig
            {
                RoomId = roomId,
                Port = Port,
                Seed = t.Seed,
                MatchTimeLimitMs = t.MatchTimeLimitMs,
                WaitingTimeoutMs = t.WaitingTimeoutMs,
                Rules = t.Rules,
                MapId = requestedMapId > 0 ? requestedMapId : t.MapId,
                ExpectedPlayers = requestedExpectedPlayers > 0 ? requestedExpectedPlayers : t.ExpectedPlayers,
                SnapshotHz = t.SnapshotHz,
                Aoi = t.Aoi,
            };
        }

        public bool HasTemplate(string templateId)
        {
            string id = string.IsNullOrEmpty(templateId) ? _defaultTemplateId : templateId;
            return _rooms.ContainsKey(id);
        }

        public int ApplyDefaultRules(global::LiteSim.Match.MatchRules defaults)
        {
            int applied = 0;
            foreach (RoomTemplate template in _rooms.Values)
            {
                if (template.HasExplicitRules) continue;
                template.Rules = defaults;
                applied++;
            }
            return applied;
        }

        public static GameRoomConfig Load(string path)
        {
            if (!File.Exists(path))
                throw new FileNotFoundException($"房间服务器配置缺失：{path}", path);
            return Parse(File.ReadAllText(path), path);
        }

        public static GameRoomConfig Parse(string json, string sourcePath = "<inline>")
        {
            if (string.IsNullOrWhiteSpace(json))
                throw new InvalidDataException($"配置为空：{sourcePath}");

            using JsonDocument doc = JsonDocument.Parse(json);
            JsonElement root = doc.RootElement;
            if (root.ValueKind != JsonValueKind.Object)
                throw new InvalidDataException($"配置根必须是对象：{sourcePath}");

            int port = RequireIntRange(root, "port", 0, 65535, sourcePath);
            int maxRooms = RequireIntRange(root, "max_rooms", 1, 65535, sourcePath);
            string audience = OptionalString(root, "audience");

            long workerCountValue = OptionalLong(root, "worker_count", 1);
            if (workerCountValue < 1 || workerCountValue > 256)
                throw new InvalidDataException($"worker_count 越界（允许 1..256）：{workerCountValue}：{sourcePath}");
            int workerCount = (int)workerCountValue;

            long mailboxCapacityValue = OptionalLong(root, "mailbox_capacity", 1024);
            if (mailboxCapacityValue < 1 || mailboxCapacityValue > 1_000_000)
                throw new InvalidDataException($"mailbox_capacity 越界（允许 1..1000000）：{mailboxCapacityValue}：{sourcePath}");
            int mailboxCapacity = (int)mailboxCapacityValue;

            if (root.TryGetProperty("combat", out _))
                throw new InvalidDataException(
                    $"combat 分区不受支持（玩法数值走 Assets/GameData/Config/*.bytes 表——见 ServerTableLoader）：{sourcePath}");

            if (!root.TryGetProperty("rooms", out JsonElement roomsEl) || roomsEl.ValueKind != JsonValueKind.Object)
                throw new InvalidDataException($"配置缺 rooms 分区（房间模板表）：{sourcePath}");

            var rooms = new Dictionary<string, RoomTemplate>(StringComparer.Ordinal);
            foreach (JsonProperty p in roomsEl.EnumerateObject())
            {
                if (p.Value.ValueKind != JsonValueKind.Object)
                    throw new InvalidDataException($"rooms.{p.Name} 必须是对象：{sourcePath}");
                rooms[p.Name] = RoomTemplate.Parse(p.Name, p.Value, sourcePath);
            }
            if (rooms.Count == 0)
                throw new InvalidDataException($"rooms 分区为空（至少一个模板）：{sourcePath}");

            string defaultId = OptionalString(root, "default_template");
            if (string.IsNullOrEmpty(defaultId)) defaultId = DefaultTemplateId;
            if (!rooms.ContainsKey(defaultId))
                throw new InvalidDataException(
                    $"default_template 指向不存在的模板：{defaultId}（可用：{string.Join(",", rooms.Keys)}）：{sourcePath}");

            string journal = OptionalString(root, "settlement_journal");
            if (string.IsNullOrEmpty(journal)) journal = "Artifacts/Outbox/settlements.journal";
            if (!journal.EndsWith(".journal", StringComparison.OrdinalIgnoreCase))
                throw new InvalidDataException(
                    $"settlement_journal 必须以 .journal 结尾（RoomServer/Data 的 .json/.bytes 参与 buildHash 哈希闭包，日志落错处会让哈希随对局漂移、两端握手全拒）：{journal}：{sourcePath}");
            if (Path.IsPathRooted(journal) && !File.Exists(journal))
            {
                string dir = Path.GetDirectoryName(journal);
                if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir))
                    throw new InvalidDataException($"settlement_journal 目录不存在：{dir}：{sourcePath}");
            }

            long outboxCapacityValue = OptionalLong(root, "settlement_outbox_capacity", 10_000);
            if (outboxCapacityValue < 1 || outboxCapacityValue > 1_000_000)
                throw new InvalidDataException(
                    $"settlement_outbox_capacity 越界（允许 1..1000000）：{outboxCapacityValue}：{sourcePath}");
            int outboxCapacity = (int)outboxCapacityValue;

            RateLimitSettings rateLimit = ParseRateLimit(root, sourcePath);
            LobbySettings lobby = LobbySettings.Parse(root, sourcePath);
            SettlementSettings settlement = SettlementSettings.Parse(root, sourcePath);

            HostTuning hostTuning = root.TryGetProperty("host_tuning", out JsonElement tuningEl)
                ? HostTuning.Parse(tuningEl, sourcePath)
                : HostTuning.Default;

            RoomDiagnosticsOptions diagnostics = RoomDiagnosticsOptions.Parse(root, sourcePath);

            long metricsPortValue = OptionalLong(root, "metrics_port", 0);
            if (metricsPortValue < 0 || metricsPortValue > 65535)
                throw new InvalidDataException($"metrics_port 越界（允许 0..65535；0 = 关闭）：{metricsPortValue}：{sourcePath}");

            long gmPortValue = OptionalLong(root, "gm_port", 0);
            if (gmPortValue < 0 || gmPortValue > 65535)
                throw new InvalidDataException($"gm_port 越界（允许 0..65535；0 = 关闭）：{gmPortValue}：{sourcePath}");
            string gmBind = OptionalString(root, "gm_bind");
            if (string.IsNullOrWhiteSpace(gmBind)) gmBind = "127.0.0.1";
            if (gmPortValue > 0 && IsWildcardBind(gmBind))
                throw new InvalidDataException(
                    $"gm_bind 不可为通配地址（{gmBind}）——运维写端点只对运维可达地址开放（云上＝隧道地址）：{sourcePath}");

            return new GameRoomConfig(sourcePath, port, maxRooms, audience, rooms, defaultId,
                workerCount, mailboxCapacity, journal, outboxCapacity, rateLimit,
                lobby, settlement,
                hostTuning, (int)metricsPortValue, (int)gmPortValue, gmBind, diagnostics);
        }

        private static RateLimitSettings ParseRateLimit(JsonElement root, string sourcePath)
        {
            if (!root.TryGetProperty("rate_limit", out JsonElement rl)) return RateLimitSettings.Default;
            if (rl.ValueKind != JsonValueKind.Object)
                throw new InvalidDataException($"rate_limit 必须是对象：{sourcePath}");

            RateLimitSettings.Lane ipConnect = ParseLane(rl, "ip", 32, 4, sourcePath);
            RateLimitSettings.Lane ipEntry = ParseLane(rl, "entry", 32, 8, sourcePath);
            RateLimitSettings.Lane accountEntry = ParseLane(rl, "account", 16, 2, sourcePath);
            RateLimitSettings.Lane sessionPackets = ParseLane(rl, "session", 256, 128, sourcePath);

            long buckets = OptionalLong(rl, "buckets", 8192);
            if (buckets < 1 || buckets > 1_000_000)
                throw new InvalidDataException($"rate_limit.buckets 越界（允许 1..1000000）：{buckets}：{sourcePath}");

            long idleMs = OptionalLong(rl, "idle_ms", 120_000);
            if (idleMs < 1_000 || idleMs > 86_400_000)
                throw new InvalidDataException($"rate_limit.idle_ms 越界（允许 1000..86400000）：{idleMs}：{sourcePath}");

            return new RateLimitSettings(ipConnect, ipEntry, accountEntry, sessionPackets, (int)buckets, idleMs);
        }

        private static RateLimitSettings.Lane ParseLane(JsonElement parent, string prefix,
            int defaultBurst, double defaultPerSec, string sourcePath)
        {
            long burst = OptionalLong(parent, prefix + "_burst", defaultBurst);
            if (burst < 1 || burst > 65_535)
                throw new InvalidDataException(
                    $"rate_limit.{prefix}_burst 越界（允许 1..65535）：{burst}：{sourcePath}");

            double perSec = OptionalDouble(parent, prefix + "_per_sec", defaultPerSec);
            if (!(perSec > 0) || perSec > 100_000)
                throw new InvalidDataException(
                    $"rate_limit.{prefix}_per_sec 越界（允许 (0,100000]）：{perSec.ToString(CultureInfo.InvariantCulture)}：{sourcePath}");

            return new RateLimitSettings.Lane((int)burst, perSec);
        }

        public const string DefaultRelativePath = "Config/roomserver.json";

        private sealed class RoomTemplate
        {
            public int ExpectedPlayers;
            public long Seed;
            public long MatchTimeLimitMs;
            public long WaitingTimeoutMs;
            public global::LiteSim.Match.MatchRules Rules;
            public bool HasExplicitRules;
            public int SnapshotHz;
            public AoiConfig Aoi;
            public int MapId;

            public static RoomTemplate Parse(string name, JsonElement el, string sourcePath)
            {
                int players = RequireIntRange(el, "expected_players", 1,
                    Server.Features.Room.Kernel.PendingInputRing.MaxPlayerCapacity, $"{sourcePath} rooms.{name}");
                long seed = OptionalLong(el, "seed", 0);
                long timeLimit = OptionalLong(el, "match_time_limit_ms", 0);
                long waitTimeout = OptionalLong(el, "waiting_timeout_ms", 0);
                if (timeLimit < 0 || waitTimeout < 0)
                    throw new InvalidDataException($"rooms.{name} 的时限不可为负：{sourcePath}");
                long mapId = OptionalLong(el, "map_id", 0);
                if (mapId < 0 || mapId > int.MaxValue)
                    throw new InvalidDataException($"rooms.{name} 的 map_id 越界（须 ≥0）：{sourcePath}");
                bool hasExplicitRules = el.TryGetProperty("match_duration_frames", out _)
                    || el.TryGetProperty("kill_limit", out _)
                    || el.TryGetProperty("respawn_delay_frames", out _)
                    || el.TryGetProperty("spawn_protection_frames", out _)
                    || el.TryGetProperty("warmup_frames", out _)
                    || el.TryGetProperty("loadout_window_frames", out _);
                global::LiteSim.Match.MatchRules defaults = global::LiteSim.Match.MatchRules.Default;
                global::LiteSim.Match.MatchRules rules;
                try
                {
                    rules = new global::LiteSim.Match.MatchRules(
                        checked((int)OptionalLong(el, "match_duration_frames", defaults.DurationFrames)),
                        checked((int)OptionalLong(el, "kill_limit", defaults.KillLimit)),
                        checked((int)OptionalLong(el, "respawn_delay_frames", defaults.RespawnDelayFrames)),
                        checked((int)OptionalLong(el, "spawn_protection_frames", defaults.SpawnProtectionFrames)),
                        checked((int)OptionalLong(el, "warmup_frames", hasExplicitRules ? 0 : defaults.WarmupFrames)),
                        checked((int)OptionalLong(el, "loadout_window_frames", defaults.LoadoutWindowFrames)));
                }
                catch (Exception ex) when (ex is ArgumentOutOfRangeException || ex is OverflowException)
                {
                    throw new InvalidDataException($"rooms.{name} 的玩法规则越界：{sourcePath}", ex);
                }

                long snapshotHzValue = OptionalLong(el, "snapshot_hz", ProtocolConstants.DefaultSnapshotHz);
                if (snapshotHzValue < ProtocolConstants.MinSnapshotHz || snapshotHzValue > ProtocolConstants.MaxSnapshotHz)
                    throw new InvalidDataException(
                        $"rooms.{name} 的 snapshot_hz 越界（允许 {ProtocolConstants.MinSnapshotHz}..{ProtocolConstants.MaxSnapshotHz}）："
                        + $"{snapshotHzValue}：{sourcePath}");

                AoiConfig aoi = ParseAoi(el, name, sourcePath);

                return new RoomTemplate
                {
                    ExpectedPlayers = players,
                    Seed = seed,
                    MatchTimeLimitMs = timeLimit,
                    WaitingTimeoutMs = waitTimeout,
                    Rules = rules,
                    HasExplicitRules = hasExplicitRules,
                    MapId = (int)mapId,
                    SnapshotHz = (int)snapshotHzValue,
                    Aoi = aoi,
                };
            }

            private static AoiConfig ParseAoi(JsonElement template, string name, string sourcePath)
            {
                if (!template.TryGetProperty("aoi", out JsonElement aoiEl)) return AoiConfig.Default;
                if (aoiEl.ValueKind != JsonValueKind.Object)
                    throw new InvalidDataException($"rooms.{name}.aoi 必须是对象：{sourcePath}");

                double cell = OptionalDouble(aoiEl, "cell_size", AoiConfig.DefaultCellSize);
                double radius = OptionalDouble(aoiEl, "radius", AoiConfig.DefaultRadius);
                double extent = OptionalDouble(aoiEl, "grid_extent_meters", AoiConfig.DefaultGridExtentMeters);
                try
                {
                    return new AoiConfig((float)cell, (float)radius, (float)extent);
                }
                catch (ArgumentOutOfRangeException ex)
                {
                    throw new InvalidDataException($"rooms.{name}.aoi 越界：{ex.Message}：{sourcePath}", ex);
                }
            }
        }

        private static bool IsWildcardBind(string host)
        {
            return string.Equals(host, "0.0.0.0", StringComparison.Ordinal)
                || string.Equals(host, "::", StringComparison.Ordinal)
                || string.Equals(host, "+", StringComparison.Ordinal)
                || string.Equals(host, "*", StringComparison.Ordinal);
        }

        private static int RequireIntRange(JsonElement parent, string name, int min, int max, string where)
        {
            if (!parent.TryGetProperty(name, out JsonElement e) || !e.TryGetInt32(out int v))
                throw new InvalidDataException($"配置缺整数字段 {name}：{where}");
            if (v < min || v > max)
                throw new InvalidDataException($"配置字段 {name}={v} 越界（允许 {min}..{max}）：{where}");
            return v;
        }

        internal static long OptionalLong(JsonElement parent, string name, long fallback)
        {
            if (!parent.TryGetProperty(name, out JsonElement e)) return fallback;
            if (e.ValueKind != JsonValueKind.Number || !e.TryGetInt64(out long v))
                throw new InvalidDataException($"字段 {name} 必须是整数");
            return v;
        }

        internal static double OptionalDouble(JsonElement parent, string name, double fallback)
        {
            if (!parent.TryGetProperty(name, out JsonElement e)) return fallback;
            if (e.ValueKind != JsonValueKind.Number || !e.TryGetDouble(out double v))
                throw new InvalidDataException($"字段 {name} 必须是数字");
            return v;
        }

        internal static string OptionalString(JsonElement parent, string name)
        {
            if (!parent.TryGetProperty(name, out JsonElement e)) return null;
            if (e.ValueKind != JsonValueKind.String)
                throw new InvalidDataException($"字段 {name} 必须是字符串");
            return e.GetString();
        }

        /// <summary>规范化文本（日志/诊断；不含密钥）。</summary>
        public string Describe()
        {
            return string.Format(CultureInfo.InvariantCulture,
                "port={0} maxRooms={1} workerCount={2} mailboxCapacity={3} audience={4} rooms=[{5}] default={6} settlementJournal={7} settlementCapacity={8} rateLimit=[ip={9} entry={10} account={11} session={12} buckets={13} idleMs={14}] lobby=[url={15} instance={16} advertise={17} heartbeatMs={18}] settlement=[url={19} intervalMs={20} backoffMs={21} timeoutMs={22}] metricsPort={23}",
                Port, MaxRooms, WorkerCount, MailboxCapacity,
                string.IsNullOrEmpty(Audience) ? "(不校验)" : Audience,
                string.Join(",", _rooms.Keys), _defaultTemplateId, SettlementJournalPath,
                SettlementOutboxCapacity,
                LaneText(RateLimit.IpConnect), LaneText(RateLimit.IpEntry),
                LaneText(RateLimit.AccountEntry), LaneText(RateLimit.SessionPackets),
                RateLimit.Buckets, RateLimit.IdleTtlMs,
                Lobby.Enabled ? Lobby.Url : "(不注册)", Lobby.InstanceId, Lobby.AdvertiseHost, Lobby.HeartbeatIntervalMs,
                Settlement.Enabled ? Settlement.SubmitUrl : "(关闭)", Settlement.IntervalMs,
                Settlement.MaxBackoffMs, Settlement.TimeoutMs, MetricsPort);
        }

        private static string LaneText(RateLimitSettings.Lane lane)
        {
            return string.Format(CultureInfo.InvariantCulture, "{0}/{1}", lane.Burst, lane.RefillPerSec);
        }
    }
}
