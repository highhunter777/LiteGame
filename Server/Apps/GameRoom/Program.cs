using LiteSim.Combat.Config;
using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Threading;
using LiteSim;
using LiteSim.Pipeline;
using LiteSim.Combat;
using LiteSim.Weapon;
using LiteSim.Map;
using LiteNet.Transport;
using LiteNet.Security.Crypto;
using Microsoft.Extensions.DependencyInjection;
using Server.Features.Room.Kernel;
using Server.Features.Logging;
using Server.Apps.GameRoom.Monitor;
using Server.Features.Hosting;
using Server.Core.Clock;
using Server.Features.Actor;
using Server.Features.Contracts.Lobby;
using Server.Features.Contracts.Profile;
using Server.Features.Room.Hosting;
using Server.Features.Diagnostics;
using Server.Apps.GameRoom.Storage;
using Server.Apps.GameRoom.Boot;
using Server.Features.Room.Tables;
using Server.Apps.GameRoom.Rooms;

namespace Server.Apps.GameRoom
{
    public static class Program
    {
        public static void Main(string[] args) => Run(args);

        public static void Run(string[] args, ActorRouter localActors = null, CancellationToken? stopping = null)
        {
            try
            {
                Console.OutputEncoding = System.Text.Encoding.UTF8;
            }
            catch (System.IO.IOException)
            {
                var utf8 = new System.Text.UTF8Encoding(false);
                Console.SetOut(new System.IO.StreamWriter(Console.OpenStandardOutput(), utf8) { AutoFlush = true });
                Console.SetError(new System.IO.StreamWriter(Console.OpenStandardError(), utf8) { AutoFlush = true });
            }

            var serverConfig = GameRoomConfig.Load(ResolveConfigPath(args));
            IInstanceRegistration localLobby = null;
            ISettlementSubmission localSettlement = null;
            if (localActors != null)
            {
                if (!serverConfig.Lobby.Enabled)
                    throw new InvalidOperationException("单进程开发入口需要配置 lobby 分区。");
                if (!localActors.CanRoute(ActorInstanceRegistration.Route))
                    throw new InvalidOperationException("LocalDev 缺少 Meta Lobby 实例注册 Actor 路由；不回退 HTTP。");
                localLobby = new ActorInstanceRegistration(localActors);

                if (serverConfig.Settlement.Enabled)
                {
                    if (!localActors.CanRoute(ActorSettlementSubmission.Route))
                        throw new InvalidOperationException(
                            "LocalDev 已启用 RoomServer 结算（settlement.submit_url），但缺少 Meta 结算 Actor 路由；不回退 HTTP。");
                    localSettlement = new ActorSettlementSubmission(localActors);
                }
            }

            if (serverConfig.Diagnostics is { Enabled: true })
            {
                Server.Features.Diagnostics.CrashCapture.Install(
                    serverConfig.Diagnostics.Directory, GameRoomHost.ServerBuildHash,
                    serverConfig.Diagnostics.LogTailLines);
            }
            HostTuning tuning = serverConfig.HostTuning;

            long durationMs = 0;
            bool quiet = false;
            int? portOverride = null;
            string combatTableDir = null;
            var ticketKeys = new List<JoinTicketKey>();
            string audienceOverride = null;
            string envelopeKeyBase64 = Environment.GetEnvironmentVariable(EnvVars.EnvelopeKey);
            string lobbyInstanceKeyBase64 = Environment.GetEnvironmentVariable(EnvVars.LobbyInstanceKey);
            string settlementInstanceKeyBase64 = Environment.GetEnvironmentVariable(EnvVars.SettlementInstanceKey);
            string ticketKeySpec = Environment.GetEnvironmentVariable(EnvVars.TicketKey);
            bool allowInsecureLocal = false;

            for (int i = 0; i < args.Length; i++)
            {
                switch (args[i])
                {
                    case "--port": if (i + 1 < args.Length) portOverride = int.Parse(args[++i]); break;
                    case "--duration": if (i + 1 < args.Length) durationMs = long.Parse(args[++i]); break;
                    case "--quiet": quiet = true; break;
                    case "--audience": if (i + 1 < args.Length) audienceOverride = args[++i]; break;
                    case "--envelope-key": if (i + 1 < args.Length) envelopeKeyBase64 = args[++i]; break;
                    case "--lobby-instance-key": if (i + 1 < args.Length) lobbyInstanceKeyBase64 = args[++i]; break;
                    case "--settlement-instance-key": if (i + 1 < args.Length) settlementInstanceKeyBase64 = args[++i]; break;
                    case "--ticket-key": if (i + 1 < args.Length) ticketKeys.Add(ParseTicketKeySpec(args[++i])); break;
                    case "--tables": if (i + 1 < args.Length) combatTableDir = args[++i]; break;
                    case "--allow-insecure-local": allowInsecureLocal = true; break;
                }
            }

            if (ticketKeys.Count == 0 && !string.IsNullOrEmpty(ticketKeySpec))
                ticketKeys.Add(ParseTicketKeySpec(ticketKeySpec));

            SecureEnvelopeOptions envelopeOptions = null;
            if (!string.IsNullOrWhiteSpace(envelopeKeyBase64))
            {
                envelopeOptions = SecureEnvelopeOptions.FromBase64(envelopeKeyBase64);
            }
            else if (!allowInsecureLocal)
            {
                throw new InvalidOperationException("RoomServer 默认拒绝裸 KCP：请提供 --envelope-key 或 LITENET_SECURE_ENVELOPE_KEY；仅本机联调可显式使用 --allow-insecure-local。");
            }

            ServerTableLoad load = combatTableDir != null
                ? ServerTableLoader.LoadTableBytes(combatTableDir)
                : ServerTableLoader.LoadFromRepo();
            CombatConfig combat = load.Combat.ToConfig();
            WeaponCatalog weapons = load.Weapons;
            int ruleTemplatesApplied = serverConfig.ApplyDefaultRules(load.Rules);

            MapData map = combatTableDir != null
                ? ServerMapLoader.LoadTableBytes(combatTableDir)
                : ServerMapLoader.LoadFromRepo();

            var mapCatalog = new ServerMapCatalog(
                combatTableDir != null
                    ? new Func<int, MapData>(id => ServerMapLoader.LoadTableBytes(combatTableDir, id))
                    : id => ServerMapLoader.LoadFromRepo(id),
                map, LiteSim.Config.MapTableProjection.DefaultMapId);

            if (portOverride.HasValue) serverConfig.OverridePort(portOverride.Value);

            LobbyRegistrationClient.Settings lobbySettings = null;
            if (serverConfig.Lobby.Enabled)
            {
                if (localLobby == null && string.IsNullOrWhiteSpace(lobbyInstanceKeyBase64))
                    throw new InvalidOperationException(
                        "RoomServer 已配置 Lobby 注册（lobby.url）但缺实例密钥：请提供 --lobby-instance-key 或环境变量 LITENET_LOBBY_INSTANCE_KEY。");
                byte[] lobbyKey = localLobby == null ? DecodeInstanceKeyOrFail(lobbyInstanceKeyBase64, "Lobby 实例密钥") : null;
                lobbySettings = new LobbyRegistrationClient.Settings
                {
                    Url = localLobby == null ? serverConfig.Lobby.Url : null,
                    InstanceId = serverConfig.Lobby.InstanceId,
                    InstanceKey = lobbyKey,
                    AdvertiseHost = serverConfig.Lobby.AdvertiseHost,
                    HeartbeatIntervalMs = (int)serverConfig.Lobby.HeartbeatIntervalMs,
                    RequestTimeoutMs = tuning.LobbyRequestTimeoutMs,
                };
            }

            SettlementSubmitService.Settings settlementSettings = null;
            if (serverConfig.Settlement.Enabled)
            {
                byte[] settlementKey = null;
                if (localSettlement == null)
                {
                    if (string.IsNullOrWhiteSpace(settlementInstanceKeyBase64))
                        throw new InvalidOperationException(
                            "RoomServer 已配置结算提交管道（settlement.submit_url）但缺**结算**实例密钥："
                            + "请提供 --settlement-instance-key 或环境变量 LITENET_SETTLEMENT_INSTANCE_KEY"
                            + "（与 Meta 的 SettlementInstanceKeyBase64 同值；结算与 Lobby 注册分权，不复用 --lobby-instance-key）。");
                    settlementKey = DecodeInstanceKeyOrFail(settlementInstanceKeyBase64, "结算提交实例密钥");
                }
                settlementSettings = new SettlementSubmitService.Settings
                {
                    Url = localSettlement == null ? serverConfig.Settlement.SubmitUrl : null,
                    InstanceKey = settlementKey,
                    IntervalMs = (int)serverConfig.Settlement.IntervalMs,
                    MaxBackoffMs = (int)serverConfig.Settlement.MaxBackoffMs,
                    RequestTimeoutMs = (int)serverConfig.Settlement.TimeoutMs,
                    RewardPolicy = NoEconomyRewardPolicy.Instance,
                };
            }

            IJoinTicketValidator ticketValidator = null;
            string audience = audienceOverride ?? serverConfig.Audience;
            if (ticketKeys.Count > 0)
            {
                ticketValidator = new HmacJoinTicketValidator(ticketKeys);
                HostLog.Raw($"[RoomServer] 票据验签已启用（kid: {string.Join(",", ticketKeys.ConvertAll(k => k.Kid))} / audience: {(string.IsNullOrEmpty(audience) ? "不校验" : audience)}）");
            }
            else
            {
                HostLog.Raw("[RoomServer] !! 未装配票据验签：token 只作非空校验（原型形态）——公网部署前必须传入 --ticket-key");
            }

            HostLog.Raw($"[RoomServer] 配置：{serverConfig.Describe()}（{serverConfig.SourcePath}）");
            HostLog.Raw($"[RoomServer] 启动（端口 {serverConfig.Port} / 容量 {serverConfig.MaxRooms} 房 / 模板 [{string.Join(",", serverConfig.TemplateIds)}] / {SimConstants.TickRate}Hz 权威步 / 快照频率与 AOI 按房间模板）");
            HostLog.Raw($"[RoomServer] buildHash={GameRoomHost.ServerBuildHash}（源码内容哈希——Sim 或协议一改即变）");
            HostLog.Raw($"[RoomServer] 战斗策略（表默认）：规则 {load.Rules.DurationFrames}/{load.Rules.KillLimit}/" +
                $"{load.Rules.RespawnDelayFrames}/{load.Rules.SpawnProtectionFrames} 已应用到 {ruleTemplatesApplied} 个未显式配置的模板");
            HostLog.Raw($"[RoomServer] 玩法数值（装载实例——所有房间同一份）：move={combat.MoveSpeed} " +
                $"gravity={combat.Gravity} hp={combat.EntityHp} dmg={combat.BaseDamage}±{combat.DamageSpread}");

            var services = new ServiceCollection();
            HostAssembly.Register(services, new HostAssembly.Inputs
            {
                Config = serverConfig,
                Audience = audience,
                TicketValidator = ticketValidator,
                EnvelopeOptions = envelopeOptions,
                CombatConfig = combat,
                Weapons = weapons,
                Map = map,
                MapCatalog = mapCatalog.Resolve,
                GameplayDigestBase = load.Digest,
                Lobby = lobbySettings,
                LocalLobbyRegistration = localLobby,
                Settlement = settlementSettings,
                LocalSettlementSubmission = localSettlement,
            });
            using var provider = HostAssembly.Build(services);

            var settlementOutbox = provider.GetRequiredService<FileSettlementOutbox>();
            if (settlementOutbox.Count > 0 || settlementOutbox.SkippedCorruptLines > 0)
                HostLog.Raw($"[RoomServer] 结算日志重放：待提交 {settlementOutbox.Count} 条（坏行跳过 {settlementOutbox.SkippedCorruptLines}）");

            _ = provider.GetRequiredService<IRoomTransport>();
            HostLog.Raw(envelopeOptions == null
                ? "[RoomServer] !! 安全信封未启用：仅允许本机联调，不得暴露公网"
                : "[RoomServer] 安全信封已启用（AES-256-GCM / HKDF-SHA256 / 64 位重放窗口）");

            var host = provider.GetRequiredService<GameRoomHost>();
            host.Ops.PrintEnabled = !quiet;

            host.Ops.BindRoomsGauge(() => host.RoomCount);
            using var metrics = serverConfig.MetricsPort > 0
                ? new MetricsHttpListener(() => host.Ops.FormatMetrics())
                : null;
            if (metrics != null)
            {
                try
                {
                    metrics.Start(serverConfig.MetricsPort);
                    HostLog.Raw($"[RoomServer] 指标出口：http://+:{serverConfig.MetricsPort}/metrics（Prometheus 文本子集，计数单源 Ops.FormatMetrics）");
                }
                catch (Exception ex)
                {
                    HostLog.Raw($"[RoomServer] !! 指标出口启动失败（端口 {serverConfig.MetricsPort}：{ex.Message}）"
                        + "——宿主继续运行，无 /metrics（Windows 非管理员需 netsh http add urlacl 或改用已授权端口）");
                    metrics.Dispose();
                }
            }

            byte[] gmKeyBytes = System.Text.Encoding.UTF8.GetBytes(
                Environment.GetEnvironmentVariable(EnvVars.GMKey) ?? string.Empty);
            using GMHttpListener gmListener = serverConfig.GMPort > 0 && gmKeyBytes.Length > 0
                ? new GMHttpListener(gmKeyBytes, action => host.GMSubmit(action),
                    () => host.RoomSummaries(includeHidden: true),
                    diagList: () => host.DiagnosticsFileList(),
                    diagResolve: name => host.DiagnosticsResolveFile(name))
                : null;
            if (gmListener != null)
            {
                try
                {
                    gmListener.Start(serverConfig.GMPort, serverConfig.GMBind);
                    HostLog.Raw($"[RoomServer] 运维(GM)端点已启用：http://{serverConfig.GMBind}:{serverConfig.GMPort}/gm/*"
                        + $"（仅 POST + 头 {GMHttpListener.KeyHeaderName}；动作在权威循环执行）");
                }
                catch (Exception ex)
                {
                    HostLog.Raw($"[RoomServer] !! 运维端点启动失败（{serverConfig.GMBind}:{serverConfig.GMPort}：{ex.Message}）"
                        + "——宿主继续运行，无 GM 端点");
                    gmListener.Dispose();
                }
            }
            else if (serverConfig.GMPort > 0)
            {
                HostLog.Raw($"[RoomServer] !! 运维(GM)端点未启用：{EnvVars.GMKey} 为空——写端点无密钥即不开");
            }

            LobbyRegistrationClient lobbyClient = provider.GetService<LobbyRegistrationClient>();
            if (lobbyClient != null)
            {
                string route = localLobby == null ? serverConfig.Lobby.Url : "local-mailbox";
                HostLog.Raw($"[RoomServer] Lobby 注册已启用：route={route} instance={serverConfig.Lobby.InstanceId} advertise={serverConfig.Lobby.AdvertiseHost}:{host.BoundPort} 心跳={serverConfig.Lobby.HeartbeatIntervalMs}ms");
                lobbyClient.Start();
            }

            SettlementSubmitService settlementSubmit = provider.GetService<SettlementSubmitService>();
            if (settlementSubmit != null)
            {
                string route = localSettlement == null ? $"http url={serverConfig.Settlement.SubmitUrl}" : "local-mailbox";
                HostLog.Raw($"[RoomServer] 结算提交管道已启用：route={route} 待提交={settlementSubmit.PendingCount} 间隔={serverConfig.Settlement.IntervalMs}ms 退避上限={serverConfig.Settlement.MaxBackoffMs}ms");
                settlementSubmit.Start();
            }

            var loop = provider.GetRequiredService<Pump>();
            if (durationMs > 0)
            {
                loop.Run(durationMs);
                var stats = loop.Stats;
                HostLog.Raw($"[RoomServer] 跑满 {durationMs}ms：房间数={host.RoomCount} ticks={stats.Ticks} " +
                    $"掉时债={stats.DroppedTimeMs}ms 放弃追帧={stats.CatchUpAbandoned} 泵失败={stats.PumpFailures}"
                    + (stats.LastPumpError != null ? $"（最近：{stats.LastPumpError}）" : string.Empty));
            }
            else
            {
                using var shutdown = new ManualResetEventSlim(false);
                using var registration = stopping?.Register(shutdown.Set);
                using var sigterm = stopping.HasValue ? null : TryRegisterSigterm(shutdown);
                if (!stopping.HasValue)
                {
                    Console.CancelKeyPress += (_, e) =>
                    {
                        e.Cancel = true;
                        shutdown.Set();
                    };
                }

                loop.Start();
                HostLog.Raw($"[RoomServer] 常驻中（Ctrl+C 优雅关闭；排空时限 {tuning.DrainGraceMs}ms"
                    + $"（看门狗 +{tuning.DrainWatchdogExtraMs}ms）；结算日志 {serverConfig.SettlementJournalPath}）");
                shutdown.Wait();

                HostLog.Raw("[RoomServer] 收到停止信号 → 开始排空");
                host.BeginDrain(host.CurrentMs + tuning.DrainGraceMs);
                var drainWatch = System.Diagnostics.Stopwatch.StartNew();
                while (!host.DrainComplete
                    && drainWatch.ElapsedMilliseconds < tuning.DrainGraceMs + tuning.DrainWatchdogExtraMs)
                {
                    Thread.Sleep(50);
                }
                if (!loop.Stop())
                {
                    HostLog.Raw($"[RoomServer] !! 权威循环未在 {Pump.DefaultStopTimeoutMs}ms 内退出（帧体阻塞）——再等 3s");
                    if (!loop.Stop(3000))
                    {
                        Environment.FailFast("[RoomServer] Pump did not stop after two shutdown waits; terminating the process without flushing the outbox or disposing the host.");
                    }
                }

                host.FlushSettlementOutbox();
                HostLog.Raw(host.DrainComplete
                    ? $"[RoomServer] 排空完成（{drainWatch.ElapsedMilliseconds}ms）：房间数={host.RoomCount} drainTimeout={host.Ops.RoomsDrainTimedOut} 结算在盒={host.SettlementOutboxPending}（待提交）"
                    : $"[RoomServer] 排空未在时限内完成（{drainWatch.ElapsedMilliseconds}ms）——按超时退出（结算在盒={host.SettlementOutboxPending}）");
            }
        }

        static string ResolveConfigPath(string[] argv)
        {
            for (int i = 0; i < argv.Length; i++)
                if (argv[i] == "--config" && i + 1 < argv.Length) return argv[i + 1];
            return GameRoomConfig.DefaultRelativePath;
        }

        static JoinTicketKey ParseTicketKeySpec(string spec)
        {
            int sep = (spec ?? string.Empty).IndexOf(':');
            if (sep <= 0 || sep == spec.Length - 1)
                throw new ArgumentException("票据密钥需要 <kid>:<base64>（原值不回显）。");
            return JoinTicketKey.FromBase64(spec.Substring(0, sep), spec.Substring(sep + 1));
        }

        static byte[] DecodeInstanceKeyOrFail(string base64, string label)
        {
            try
            {
                return Convert.FromBase64String(base64);
            }
            catch (FormatException)
            {
                throw new InvalidOperationException(label + "必须是 Base64（原值不回显）。");
            }
        }

        static PosixSignalRegistration TryRegisterSigterm(ManualResetEventSlim shutdown)
        {
            try
            {
                return PosixSignalRegistration.Create(PosixSignal.SIGTERM, context =>
                {
                    context.Cancel = true;
                    shutdown.Set();
                });
            }
            catch (Exception)
            {
                return null;
            }
        }
    }

    static class EnvVars
    {
        public const string EnvelopeKey = "LITENET_SECURE_ENVELOPE_KEY";
        public const string LobbyInstanceKey = "LITENET_LOBBY_INSTANCE_KEY";
        public const string SettlementInstanceKey = "LITENET_SETTLEMENT_INSTANCE_KEY";
        public const string TicketKey = "LITENET_TICKET_KEY";
        public const string GMKey = "LITENET_GM_KEY";
    }
}
