using System;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using MongoDB.Driver;
using Server.Apps.Meta.Auth;
using Server.Apps.Meta.Loadout;
using Server.Apps.Meta.Lobby;
using LiteSim.Weapon;
using Server.Features.Room.Tables;
using Server.Apps.Meta.Matchmaking;
using Server.Apps.Meta.Ops;
using Server.Apps.Meta.Profile;
using Server.Apps.Meta.Storage;
using Server.Apps.Meta.Storage.Mongo;
using Server.Apps.Meta.Auth.Mongo;
using Server.Apps.Meta.Profile.Mongo;
using Server.Features.Actor;
using Server.Features.Contracts.Lobby;
using Server.Features.Contracts.Persistence;
using Server.Features.Contracts.Profile;
using MetaOps = Server.Apps.Meta.Ops.Ops;

namespace Server.Apps.Meta
{
    /// <summary>
    /// Meta 宿主装配·**模块注册段**（《服务端宿主结构拆分专项设计》批 7A）。
    /// </summary>
    internal static class MetaServiceRegistration
    {
        private const string TestRoomKeyEnvironmentVariable = "LITEGAME_GM_ROOM_KEY";

        /// <summary>观测面恒启用；其余服务按启动配置装配。</summary>
        internal static void AddMetaServices(IServiceCollection services, MetaConfig boot)
        {
            // ---- 观测面（§11.2）：进程级单例，计数就地累加 ----
            services.AddSingleton(_ => new MetaOps(() => DateTime.UtcNow));

            bool storageConfigured = !string.IsNullOrWhiteSpace(boot.MongoConnectionString);
            AddAuthServices(services, boot, storageConfigured);
            AddLobbyServices(services, boot);
            services.AddSingleton(sp => ActorRouter.Build(routes =>
            {
                if (sp.GetService<LobbyMailbox>() is LobbyMailbox lobby)
                    routes.Register(ActorInstanceRegistration.Route, lobby.RegisterAsync);
                if (sp.GetService<SettlementMailbox>() is SettlementMailbox settlement)
                    routes.Register(ActorSettlementSubmission.Route, settlement.SubmitAsync);
            }));
            if (!storageConfigured) return;

            AddPersistenceServices(services);
            services.AddHostedService(sp => new MigrationStartupService(
                sp.GetRequiredService<ISchemaMigrator>(), MongoMigrations.LatestVersion));
            AddProfileServices(services, boot.EnableSampleEndpoints);
        }

        /// <summary>签名密钥启用令牌服务；游客登录还需要真实账号存储。</summary>
        private static void AddAuthServices(IServiceCollection services, MetaConfig boot, bool storageConfigured)
        {
            if (string.IsNullOrWhiteSpace(boot.AuthSigningKeyBase64)) return;

            services.AddSingleton(sp =>
            {
                MetaConfig meta = sp.GetRequiredService<IOptions<MetaConfig>>().Value;
                return new AccessTokenService(
                    Convert.FromBase64String(meta.AuthSigningKeyBase64),
                    meta.AuthKeyId,
                    meta.AuthAudience,
                    meta.AuthTokenTtlSeconds,
                    () => DateTimeOffset.UtcNow.ToUnixTimeMilliseconds());
            });

            if (!storageConfigured) return;

            services.AddSingleton(sp => new GuestLoginUseCase(
                sp.GetRequiredService<IAccountStore>(),
                sp.GetRequiredService<AccessTokenService>(),
                () => DateTime.UtcNow));
        }

        /// <summary>Lobby（R3：实例注册 + Join Ticket 签发；配置密钥才启用，消费值同走 IOptions）。
        /// 两把密钥成对配置才启用（半段配置＝未启用，校验器负责在成对时拒绝非法值）。</summary>
        private static void AddLobbyServices(IServiceCollection services, MetaConfig boot)
        {
            bool lobbyConfigured = !string.IsNullOrWhiteSpace(boot.LobbyInstanceKeyBase64)
                && !string.IsNullOrWhiteSpace(boot.LobbyTicketKeyBase64);
            if (!lobbyConfigured) return;

            services.AddSingleton(sp =>
            {
                MetaConfig meta = sp.GetRequiredService<IOptions<MetaConfig>>().Value;
                Func<long> nowMs = () => DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
                var registry = new InstanceRegistry(
                    meta.LobbyRegistryCapacity,
                    meta.LobbyHeartbeatTtlSeconds * 1000L,
                    nowMs);
                var signer = new LobbyTicketSigner(
                    meta.LobbyTicketKeyId,
                    Convert.FromBase64String(meta.LobbyTicketKeyBase64),
                    meta.LobbyTicketAudience);
                var ticket = new JoinTicketIssueUseCase(
                    registry, signer,
                    meta.LobbyDefaultRoomId,
                    meta.LobbyTicketTtlSeconds * 1000L,
                    nowMs,
                    // 测试房口令：只走机器级环境变量（不入配置文件/仓库）。空 = 测试房功能关闭。
                    Environment.GetEnvironmentVariable(TestRoomKeyEnvironmentVariable));
                var create = new CreateRoomUseCase(ticket, registry, nowMs);
                return new LobbyMailbox(registry, ticket, create, sp.GetRequiredService<MetaOps>(),
                    meta.LobbyRegistryCapacity, sp.GetService<LoadoutUseCase>());
            });
            services.AddSingleton<IInstanceRegistration, ActorInstanceRegistration>();
            services.AddSingleton<ILobbyRequests>(sp => sp.GetRequiredService<LobbyMailbox>());
            services.AddSingleton(sp => new MatchmakingService(
                sp.GetRequiredService<ILobbyRequests>(),
                () => DateTimeOffset.UtcNow.ToUnixTimeMilliseconds()));
            services.AddSingleton(sp => new CustomRoomService(
                sp.GetRequiredService<ILobbyRequests>(),
                () => DateTimeOffset.UtcNow.ToUnixTimeMilliseconds()));
            services.AddHostedService<LobbyMailbox>(sp => sp.GetRequiredService<LobbyMailbox>());
        }

        /// <summary>
        /// 仅在配置了 Mongo 连接串时装配存储端口与就绪探针。
        /// </summary>
        private static void AddPersistenceServices(IServiceCollection services)
        {
            services.AddSingleton(sp =>
            {
                MetaConfig meta = sp.GetRequiredService<IOptions<MetaConfig>>().Value;
                MongoClientSettings settings =
                    MongoClientSettings.FromUrl(MongoUrl.Create(meta.MongoConnectionString));
                settings.ServerSelectionTimeout =
                    TimeSpan.FromMilliseconds(meta.MongoServerSelectionTimeoutMs);
                return (IMongoClient)new MongoClient(settings);
            });
            services.AddSingleton(sp => sp.GetRequiredService<IMongoClient>()
                .GetDatabase(sp.GetRequiredService<IOptions<MetaConfig>>().Value.MongoDatabaseName));
            services.AddSingleton<ISettlementLedger>(sp =>
                new MongoSettlementLedger(sp.GetRequiredService<IMongoDatabase>()));
            services.AddSingleton<IAccountStore>(sp =>
                new MongoAccountStore(
                    sp.GetRequiredService<IMongoDatabase>(),
                    () => DateTime.UtcNow));
            services.AddSingleton<ISchemaVersionStore, MongoSchemaVersionStore>();
            services.AddSingleton<ISchemaMigrator>(sp =>
                new SchemaMigrationRunner(
                    MongoMigrations.All(sp.GetRequiredService<IMongoDatabase>()),
                    sp.GetRequiredService<ISchemaVersionStore>()));
            services.AddSingleton<IMatchResultArchive>(sp =>
                new MongoMatchResultArchive(
                    sp.GetRequiredService<IMongoDatabase>(),
                    () => DateTime.UtcNow));
            services.AddSingleton<ILoadoutStore>(sp =>
                new MongoLoadoutStore(
                    sp.GetRequiredService<IMongoDatabase>(),
                    () => DateTime.UtcNow));
            services.AddSingleton<LoadoutUseCase>(sp =>
                new LoadoutUseCase(
                    sp.GetRequiredService<ILoadoutStore>(),
                    LoadMetaWeaponCatalog()));
            services.AddSingleton<StorageReadinessProbe>();
        }

        private static WeaponCatalog LoadMetaWeaponCatalog()
        {
            try { return ServerTableLoader.LoadFromRepo().Weapons; }
            catch { return WeaponCatalog.Default; }
        }

        private static void AddProfileServices(IServiceCollection services, bool enableSampleEndpoints)
        {
            services.AddSingleton(sp => new ApplyMatchResultUseCase(
                sp.GetRequiredService<ISettlementLedger>(),
                sp.GetRequiredService<IMatchResultArchive>()));
            services.AddSingleton(sp => new SettlementMailbox(
                sp.GetRequiredService<ApplyMatchResultUseCase>(), sp.GetRequiredService<MetaOps>()));
            services.AddSingleton<ISettlementSubmission, ActorSettlementSubmission>();
            services.AddHostedService<SettlementMailbox>(sp => sp.GetRequiredService<SettlementMailbox>());
            if (enableSampleEndpoints) services.AddSingleton<SettlementSampleUseCase>();
        }
    }
}
