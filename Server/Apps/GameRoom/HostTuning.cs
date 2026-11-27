using System;
using System.Globalization;
using System.IO;
using System.Text.Json;
using Server.Features.Room.Hosting;
using Server.Apps.GameRoom.Rooms.Admission;
using Server.Apps.GameRoom.Storage;

namespace Server.Apps.GameRoom
{
    /// <summary>
    /// 宿主运行期调参（排空宽限/Ops 间隔/入包上限/会话清理与静默/重连票据/压实阈值/GM 队列容量）。
    /// </summary>
    public sealed class HostTuning
    {
        public const int DefaultDrainGraceMs = 5_000;
        public const int DefaultDrainWatchdogExtraMs = 2_000;
        public const int DefaultOpsIntervalMs = 5_000;
        public const int DefaultMaxInboundPacketBytes = 4096;
        public const int DefaultSessionCleanupIntervalTicks = 600;
        public const int DefaultSessionUnseatedIdleTtlMs = 60 * 1000;
        public const int DefaultLobbyRequestTimeoutMs = 5_000;
        public const long DefaultReconnectTicketTtlMs = ReconnectService.TicketTtlMs;
        public const int DefaultReconnectCapacity = ReconnectService.DefaultCapacity;
        public const int DefaultOutboxCompactThresholdMarks = FileSettlementOutbox.DefaultCompactThresholdMarks;
        public const int DefaultGMQueueCapacity = 64;

        public readonly int DrainGraceMs;
        public readonly int DrainWatchdogExtraMs;
        public readonly int OpsIntervalMs;
        public readonly int MaxInboundPacketBytes;
        public readonly int SessionCleanupIntervalTicks;
        public readonly int SessionUnseatedIdleTtlMs;
        public readonly int LobbyRequestTimeoutMs;
        public readonly long ReconnectTicketTtlMs;
        public readonly int ReconnectCapacity;
        public readonly int OutboxCompactThresholdMarks;
        public readonly int GMQueueCapacity;

        public static readonly HostTuning Default = new HostTuning(
            DefaultDrainGraceMs, DefaultDrainWatchdogExtraMs, DefaultOpsIntervalMs, DefaultMaxInboundPacketBytes,
            DefaultSessionCleanupIntervalTicks, DefaultSessionUnseatedIdleTtlMs, DefaultLobbyRequestTimeoutMs,
            DefaultReconnectTicketTtlMs, DefaultReconnectCapacity, DefaultOutboxCompactThresholdMarks,
            DefaultGMQueueCapacity);

        private HostTuning(int drainGraceMs, int drainWatchdogExtraMs, int opsIntervalMs,
            int maxInboundPacketBytes, int sessionCleanupIntervalTicks, int sessionUnseatedIdleTtlMs,
            int lobbyRequestTimeoutMs, long reconnectTicketTtlMs, int reconnectCapacity,
            int outboxCompactThresholdMarks, int gmQueueCapacity)
        {
            DrainGraceMs = drainGraceMs;
            DrainWatchdogExtraMs = drainWatchdogExtraMs;
            OpsIntervalMs = opsIntervalMs;
            MaxInboundPacketBytes = maxInboundPacketBytes;
            SessionCleanupIntervalTicks = sessionCleanupIntervalTicks;
            SessionUnseatedIdleTtlMs = sessionUnseatedIdleTtlMs;
            LobbyRequestTimeoutMs = lobbyRequestTimeoutMs;
            ReconnectTicketTtlMs = reconnectTicketTtlMs;
            ReconnectCapacity = reconnectCapacity;
            OutboxCompactThresholdMarks = outboxCompactThresholdMarks;
            GMQueueCapacity = gmQueueCapacity;
        }

        public static HostTuning Parse(JsonElement el, string sourcePath)
        {
            if (el.ValueKind != JsonValueKind.Object)
                throw new InvalidDataException($"host_tuning 分区必须是对象：{sourcePath}");

            return new HostTuning(
                Int(el, "drain_grace_ms", DefaultDrainGraceMs, 0, 600_000, sourcePath),
                Int(el, "drain_watchdog_extra_ms", DefaultDrainWatchdogExtraMs, 0, 600_000, sourcePath),
                Int(el, "ops_interval_ms", DefaultOpsIntervalMs, 1_000, 600_000, sourcePath),
                Int(el, "max_inbound_packet_bytes", DefaultMaxInboundPacketBytes, 64, 1_048_576, sourcePath),
                Int(el, "session_cleanup_interval_ticks", DefaultSessionCleanupIntervalTicks, 1, 1_000_000, sourcePath),
                Int(el, "session_unseated_idle_ttl_ms", DefaultSessionUnseatedIdleTtlMs, 1_000, 86_400_000, sourcePath),
                Int(el, "lobby_request_timeout_ms", DefaultLobbyRequestTimeoutMs, 100, 600_000, sourcePath),
                Long(el, "reconnect_ticket_ttl_ms", DefaultReconnectTicketTtlMs, 1_000, 86_400_000, sourcePath),
                Int(el, "reconnect_capacity", DefaultReconnectCapacity, 1, 1_000_000, sourcePath),
                Int(el, "outbox_compact_threshold_marks", DefaultOutboxCompactThresholdMarks, 1, 1_000_000, sourcePath),
                Int(el, "gm_queue_capacity", DefaultGMQueueCapacity, 1, 1024, sourcePath));
        }

        private static int Int(JsonElement el, string name, int fallback, int min, int max, string where)
        {
            if (!el.TryGetProperty(name, out JsonElement e)) return fallback;
            if (e.ValueKind != JsonValueKind.Number || !e.TryGetInt32(out int v))
                throw new InvalidDataException($"字段 host_tuning.{name} 必须是整数：{where}");
            if (v < min || v > max)
                throw new InvalidDataException($"字段 host_tuning.{name}={v} 越界（允许 {min}..{max}）：{where}");
            return v;
        }

        private static long Long(JsonElement el, string name, long fallback, long min, long max, string where)
        {
            if (!el.TryGetProperty(name, out JsonElement e)) return fallback;
            if (e.ValueKind != JsonValueKind.Number || !e.TryGetInt64(out long v))
                throw new InvalidDataException($"字段 host_tuning.{name} 必须是整数：{where}");
            if (v < min || v > max)
                throw new InvalidDataException($"字段 host_tuning.{name}={v} 越界（允许 {min}..{max}）：{where}");
            return v;
        }

        public string Describe()
        {
            return string.Format(CultureInfo.InvariantCulture,
                "drain={0}+{1}ms opsMs={2} maxPacket={3} cleanupTicks={4} idleTtlMs={5} lobbyTimeoutMs={6} "
                + "reconnect=[ttlMs={7} capacity={8}] outboxCompactMarks={9} gmQueueCapacity={10}",
                DrainGraceMs, DrainWatchdogExtraMs, OpsIntervalMs, MaxInboundPacketBytes,
                SessionCleanupIntervalTicks, SessionUnseatedIdleTtlMs, LobbyRequestTimeoutMs,
                ReconnectTicketTtlMs, ReconnectCapacity, OutboxCompactThresholdMarks, GMQueueCapacity);
        }
    }
}
