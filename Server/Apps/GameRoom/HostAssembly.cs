using LiteSim.Combat.Config;
using System;
using Microsoft.Extensions.DependencyInjection;
using LiteSim;
using LiteSim.Combat;
using LiteSim.Weapon;
using LiteSim.Map;
using LiteNet.Transport;
using LiteNet.Transport.Kcp;
using LiteNet.Security.Envelope;
using LiteNet.Security.Crypto;
using Server.Features.Room.Hosting;
using Server.Core.Clock;
using Server.Features.Hosting;
using Server.Features.Logging;
using Server.Features.Contracts.Lobby;
using Server.Features.Contracts.Profile;
using Server.Apps.GameRoom;
using Server.Apps.GameRoom.Rooms.Admission;
using Server.Apps.GameRoom.Monitor;
using Server.Apps.GameRoom.Storage;
using Server.Apps.GameRoom.Boot;
using Server.Apps.GameRoom.Rooms;

namespace Server.Apps.GameRoom
{
    /// <summary>
    /// 宿主组合根（《服务端宿主装配收敛专项设计》批1）：MS DI 装配收敛。
    /// </summary>
    public static class HostAssembly
    {
        /// <summary>装配输入——Program 完成 CLI/配置/密钥处理后的产物。</summary>
        public sealed class Inputs
        {
            /// <summary>服务端配置（必需：房间模板/容量/Worker 参/结算日志路径）。</summary>
            public GameRoomConfig Config;

            /// <summary>票据受众标识（可空 = 不做受众校验）。</summary>
            public string Audience;

            /// <summary>票据验签器（可 null = 未装配——token 只作原型级非空校验）。</summary>
            public IJoinTicketValidator TicketValidator;

            /// <summary>安全信封选项（可 null = 裸 KCP——仅 --allow-insecure-local 路径）。</summary>
            public SecureEnvelopeOptions EnvelopeOptions;

            /// <summary>玩法数值实例（必填——服务端必须显式传入装载产物 `ServerCombatConfig.ToConfig()`）。</summary>
            public CombatConfig? CombatConfig;

            /// <summary>武器表实例（必填——服务端必须显式传入装载产物 `ServerTableLoad.Weapons`）。</summary>
            public WeaponCatalog Weapons;

            /// <summary>判定地图实例（必填——服务端必须显式传入 `ServerMapLoader` 装载产物 `MapData`）。</summary>
            public MapData Map;

            /// <summary>判定面表字节基摘要（= `ServerTableLoad.Digest`）。</summary>
            public uint GameplayDigestBase;

            /// <summary>多图目录（可 null = 单图形态）：行键 → 判定图。</summary>
            public Func<int, MapData> MapCatalog;

            /// <summary>Lobby 注册参数（可 null = 不注册）。</summary>
            public LobbyRegistrationClient.Settings Lobby;

            /// <summary>同进程 Lobby 注册端口；提供时不发送 HTTP。</summary>
            public IInstanceRegistration LocalLobbyRegistration;

            /// <summary>结算提交管道参数（可 null = 不提交）。</summary>
            public SettlementSubmitService.Settings Settlement;

            /// <summary>同进程结算提交端口；提供时不发送 HTTP。</summary>
            public ISettlementSubmission LocalSettlementSubmission;
        }

        /// <summary>注册宿主对象图（装配期 only）。</summary>
        public static void Register(IServiceCollection services, Inputs inputs)
        {
            if (services == null) throw new ArgumentNullException(nameof(services));
            if (inputs == null) throw new ArgumentNullException(nameof(inputs));
            GameRoomConfig config = inputs.Config
                ?? throw new ArgumentException("装配输入 Config 不能为空", nameof(inputs));
            CombatConfig combat = inputs.CombatConfig
                ?? throw new ArgumentException(
                    "装配输入 CombatConfig 不能为空——服务端必须显式传入玩法数值装载产物（不得静默跑默认值）",
                    nameof(inputs));
            WeaponCatalog weapons = inputs.Weapons
                ?? throw new ArgumentException(
                    "装配输入 Weapons 不能为空——服务端必须显式传入武器表装载产物（不得静默跑默认表）",
                    nameof(inputs));
            MapData map = inputs.Map
                ?? throw new ArgumentException(
                    "装配输入 Map 不能为空——服务端必须显式传入地图装载产物（ServerMapLoader；D22：无回退地图）",
                    nameof(inputs));

            services.AddSingleton(config);
            if (inputs.EnvelopeOptions != null) services.AddSingleton(inputs.EnvelopeOptions);
            if (inputs.TicketValidator != null) services.AddSingleton<IJoinTicketValidator>(inputs.TicketValidator);

            services.AddSingleton(_ => FileSettlementOutbox.Open(
                config.SettlementJournalPath, config.SettlementOutboxCapacity,
                config.HostTuning.OutboxCompactThresholdMarks));
            services.AddSingleton<ISettlementOutbox>(sp => sp.GetRequiredService<FileSettlementOutbox>());

            services.AddSingleton<IRoomTransport>(sp =>
            {
                var kcp = new KcpTransportServer();
                SecureEnvelopeOptions options = sp.GetService<SecureEnvelopeOptions>();
                return options == null ? (IRoomTransport)kcp : new SecureEnvelopeRoomTransport(kcp, options);
            });

            services.AddSingleton(_ => new Ops());
            services.AddSingleton(sp => GameRoomHost.CreateRateLimiter(sp.GetRequiredService<GameRoomConfig>()));
            services.AddSingleton(sp => GameRoomHost.CreateSessionRegistry(
                sp.GetRequiredService<GameRoomConfig>(), firstRoom: null));
            services.AddSingleton(sp => GameRoomHost.CreateReconnectService(sp.GetRequiredService<GameRoomConfig>()));
            services.AddSingleton(sp => GameRoomHost.CreateAdmissionGate(
                sp.GetService<IJoinTicketValidator>(),
                sp.GetRequiredService<RateLimiter>(),
                sp.GetRequiredService<IRoomTransport>(),
                inputs.Audience,
                config));

            string audience = inputs.Audience;
            services.AddSingleton(sp => new GameRoomHost(
                sp.GetRequiredService<IRoomTransport>(),
                new GameRoomHostOptions
                {
                    TicketValidator = sp.GetService<IJoinTicketValidator>(),
                    Audience = audience,
                    GameRoomConfig = config,
                    SettlementOutbox = sp.GetRequiredService<ISettlementOutbox>(),
                    Ops = sp.GetRequiredService<Ops>(),
                    RateLimiter = sp.GetRequiredService<RateLimiter>(),
                    Admission = sp.GetRequiredService<JoinAdmissionGate>(),
                    Sessions = sp.GetRequiredService<SessionRegistry>(),
                    Reconnects = sp.GetRequiredService<ReconnectService>(),
                    MailboxRouting = true,
                    DrainMailboxesImmediately = false,
                    WorkerExecution = true,
                    CombatConfig = combat,
                    Weapons = weapons,
                    Map = map,
                    MapCatalog = inputs.MapCatalog,
                    GameplayDigestBase = inputs.GameplayDigestBase,
                }));

            services.AddSingleton(sp =>
            {
                GameRoomHost host = sp.GetRequiredService<GameRoomHost>();
                var loop = new Pump(
                    StopwatchClock.Instance, ThreadSleepDelay.Instance, host.Pump, Pump.SimTickHz,
                    onPumpError: ex =>
                        HostLog.Error("Loop", "权威帧体异常（已吸收，循环继续）："
                            + ex.GetType().Name + ": " + ex.Message));
                host.LoopStats = loop.Stats;
                return loop;
            });

            if (inputs.Lobby != null)
            {
                services.AddSingleton(sp =>
                {
                    GameRoomHost host = sp.GetRequiredService<GameRoomHost>();
                    return new LobbyRegistrationClient(inputs.Lobby, () =>
                    {
                        var rooms = host.RoomSummaries(out int registeredRooms, out int occupiedSeats);
                        return new LobbyRegistrationClient.Snapshot
                        {
                            BuildHash = GameRoomHost.ServerBuildHash,
                            MaxRooms = host.MaxRooms,
                            RoomCount = registeredRooms,
                            MaxPlayers = host.MaxRooms * config.MaxExpectedPlayers,
                            PlayerCount = occupiedSeats,
                            Draining = host.Draining,
                            Port = host.BoundPort,
                            Rooms = rooms,
                        };
                    }, msg => HostLog.Info("Lobby", msg), registration: inputs.LocalLobbyRegistration);
                });
            }

            if (inputs.Settlement != null)
            {
                services.AddSingleton(sp => new SettlementSubmitService(
                    inputs.Settlement,
                    sp.GetRequiredService<ISettlementOutbox>(),
                    msg => HostLog.Info("Settle", msg),
                    submission: inputs.LocalSettlementSubmission));
            }
        }

        /// <summary>标准构建：ValidateOnBuild/ValidateScopes 常开（启动期一次性成本）。</summary>
        public static ServiceProvider Build(IServiceCollection services)
        {
            if (services == null) throw new ArgumentNullException(nameof(services));
            return services.BuildServiceProvider(new ServiceProviderOptions
            {
                ValidateOnBuild = true,
                ValidateScopes = true,
            });
        }
    }
}
