using LiteGame.Business.Account.Login.Logic;
using LiteGame.Business.Account.Login.Logic.Contracts;
using LiteGame.Business.Lobby.Rooms.Logic;
using LiteGame.Business.Lobby.Rooms.Logic.Contracts;
using LiteGame.Business.Lobby.Rooms.Logic.Http;
using LiteGame.App.Boot;
using LiteGame.App.Domains;
using LiteGame.Business.Lobby.Records.Logic;
using LiteGame.Business.Lobby.Records.Logic.Contracts;
using LiteGame.App.Contracts.BattleLifecycle;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Threading;
using Cysharp.Threading.Tasks;
using LiteFramework;
using LiteGame;
using LiteSim.Config;

using LiteTesting.Unity;
using LiteProtocol.MetaWire;
using LiteProtocol.MetaWire.Join;
using LiteProtocol.MetaWire.Lobby;
using LiteProtocol.MetaWire.Login;
using LiteProtocol.MetaWire.Match;
using NUnit.Framework;
using UnityEngine.TestTools;

using LiteFramework.Core.Event;
using LiteFramework.Core.Logging;
using LiteFramework.Core.Scope;
using LiteFramework.Services.Identity;



namespace LiteGame.Tests.EditMode
{
    /// <summary>
    /// Meta 账户域边界（方案 C / AC2）：登录开域、登出/软硬关闭、重登恰一次、门面切换、401×4 单点重入、
    /// 令牌不外泄；另保 13 例纯 Meta 边界（取票/建房取票参数与错误、取消令牌透传、部署事实）。
    /// </summary>
    public sealed class MetaEntryEditModeTests : UnityTestBase
    {
        private const string AccountId = "acc-1";
        private const string AccessToken = "tok-1";
        private const string DeviceId = "device-1";
        private const string ServerUrl = "http://meta.test";
        private const string NotLoggedInCode = "entry.not-logged-in";

        private sealed class FakeMetaClient : global::LiteGame.Business.Lobby.Rooms.Logic.Contracts.ILobbyMetaClient, IAccountMetaClient
        {
            public MetaCall<GuestLoginInfo> GuestLogin = MetaCall<GuestLoginInfo>.OkResult(
                new GuestLoginInfo { AccountId = AccountId, AccessToken = AccessToken, ExpiresAtMs = 1 });
            public MetaCall<JoinTicketInfo> JoinTicket = Ticket("Room-A", "ins-1", "203.0.113.7:17777", "tkt-1");
            public MetaCall<JoinTicketInfo> CreateRoomResult = Ticket("R-NEW001", "ins-2", "203.0.113.7:17778", "tkt-2");
            public MetaCall<IReadOnlyList<LobbyInstanceView>> Rooms =
                MetaCall<IReadOnlyList<LobbyInstanceView>>.OkResult(new LobbyInstanceView[0]);
            public MetaCall<IReadOnlyList<MatchRecordInfo>> Records =
                MetaCall<IReadOnlyList<MatchRecordInfo>>.OkResult(new MatchRecordInfo[0]);

            /// <summary>true = 所有令牌调用返回 401（<see cref="MetaFailure.IsAuthLost"/> 判据）。</summary>
            public bool AuthLost;

            public string SeenDeviceId;
            public string SeenRoomId;
            public string SeenBuildHash;
            public string SeenAccessToken;
            public int SeenMapId = -1;
            public int SeenExpectedPlayers = -1;
            public string SeenTemplate;
            public string SeenGmKey;
            public CancellationToken SeenTicketToken;
            public CancellationToken SeenCreateToken;
            public int TicketCalls;
            public int CreateRoomCalls;
            public int ListRoomsCalls;
            public int ListRecordsCalls;

            public Func<CancellationToken, UniTask> BeforeReturn;
            private async UniTask<MetaCall<T>> Complete<T>(MetaCall<T> result, CancellationToken ct)
            {
                if (BeforeReturn != null) await BeforeReturn(ct);
                return result;
            }

            public int TokenCalls => TicketCalls + CreateRoomCalls + ListRoomsCalls + ListRecordsCalls;

            public static MetaCall<JoinTicketInfo> Ticket(string roomId, string instanceId, string address,
                string ticket)
                => MetaCall<JoinTicketInfo>.OkResult(new JoinTicketInfo
                {
                    InstanceId = instanceId,
                    Address = address,
                    RoomId = roomId,
                    Ticket = ticket,
                    ExpiresAtMs = 1,
                });

            public UniTask<MetaCall<GuestLoginInfo>> GuestLoginAsync(string deviceId, CancellationToken ct = default)
            {
                SeenDeviceId = deviceId;
                return UniTask.FromResult(GuestLogin);
            }

            public UniTask<MetaCall<JoinTicketInfo>> RequestJoinTicketAsync(string accessToken, string roomId,
                string buildHash, CancellationToken ct = default)
            {
                TicketCalls++;
                SeenAccessToken = accessToken;
                SeenRoomId = roomId;
                SeenBuildHash = buildHash;
                SeenTicketToken = ct;
                return Complete(AuthLost ? AuthLostCall<JoinTicketInfo>() : JoinTicket, ct);
            }

            public UniTask<MetaCall<JoinTicketInfo>> CreateRoomAsync(string accessToken, string buildHash, int mapId = 0,
                int expectedPlayers = 0, string template = null, string gmKey = null,
                CancellationToken ct = default)
            {
                CreateRoomCalls++;
                SeenAccessToken = accessToken;
                SeenBuildHash = buildHash;
                SeenMapId = mapId;
                SeenExpectedPlayers = expectedPlayers;
                SeenTemplate = template;
                SeenGmKey = gmKey;
                SeenCreateToken = ct;
                return Complete(AuthLost ? AuthLostCall<JoinTicketInfo>() : CreateRoomResult, ct);
            }

            public UniTask<MetaCall<IReadOnlyList<LobbyInstanceView>>> ListRoomsAsync(string accessToken,
                CancellationToken ct = default)
            {
                ListRoomsCalls++;
                SeenAccessToken = accessToken;
                return Complete(AuthLost ? AuthLostCall<IReadOnlyList<LobbyInstanceView>>() : Rooms, ct);
            }

            public UniTask<MetaCall<IReadOnlyList<MatchRecordInfo>>> ListRecentMatchesAsync(string accessToken, int limit,
                CancellationToken ct = default)
            {
                ListRecordsCalls++;
                SeenAccessToken = accessToken;
                return Complete(AuthLost ? AuthLostCall<IReadOnlyList<MatchRecordInfo>>() : Records, ct);
            }

            public UniTask<MetaCall<CustomRoomView>> CreateCustomRoomAsync(string accessToken, string buildHash, int mapId = 0,
                int expectedPlayers = 0, string template = null, string gmKey = null, CancellationToken ct = default)
            {
                CreateRoomCalls++;
                SeenAccessToken = accessToken;
                SeenBuildHash = buildHash;
                SeenMapId = mapId;
                SeenExpectedPlayers = expectedPlayers;
                SeenTemplate = template;
                SeenGmKey = gmKey;
                SeenCreateToken = ct;
                return Complete(AuthLost ? AuthLostCall<CustomRoomView>() : MetaCall<CustomRoomView>.OkResult(
                    new CustomRoomView { RoomId = "Room-Create", Status = "waiting", MapId = mapId, ExpectedPlayers = expectedPlayers }), ct);
            }

            public UniTask<MetaCall<CustomRoomView>> JoinCustomRoomAsync(string accessToken, string roomId, string buildHash,
                CancellationToken ct = default)
            {
                SeenAccessToken = accessToken;
                SeenRoomId = roomId;
                SeenBuildHash = buildHash;
                return Complete(AuthLost ? AuthLostCall<CustomRoomView>() : MetaCall<CustomRoomView>.OkResult(
                    new CustomRoomView { RoomId = roomId ?? "Room-Join", Status = "waiting" }), ct);
            }

            public UniTask<MetaCall<bool>> LeaveCustomRoomAsync(string accessToken, CancellationToken ct = default)
                => Complete(AuthLost ? AuthLostCall<bool>() : MetaCall<bool>.OkResult(true), ct);

            public UniTask<MetaCall<CustomRoomView>> GetCurrentCustomRoomAsync(string accessToken, CancellationToken ct = default)
                => Complete(AuthLost ? AuthLostCall<CustomRoomView>() : MetaCall<CustomRoomView>.OkResult(
                    new CustomRoomView { Status = "none" }), ct);

            public UniTask<MetaCall<CustomRoomView>> StartCustomRoomAsync(string accessToken, string buildHash,
                CancellationToken ct = default)
                => Complete(AuthLost ? AuthLostCall<CustomRoomView>() : MetaCall<CustomRoomView>.OkResult(
                    new CustomRoomView { RoomId = "Room-Start", Status = "starting" }), ct);

            public UniTask<MetaCall<LiteProtocol.MetaWire.Matchmaking.PartyInfo>> CreatePartyAsync(string accessToken, int modeId, CancellationToken ct = default)
                => Complete(default(MetaCall<LiteProtocol.MetaWire.Matchmaking.PartyInfo>), ct);
            public UniTask<MetaCall<LiteProtocol.MetaWire.Matchmaking.PartyInfo>> JoinPartyAsync(string accessToken, string partyCode, CancellationToken ct = default)
                => Complete(default(MetaCall<LiteProtocol.MetaWire.Matchmaking.PartyInfo>), ct);
            public UniTask<MetaCall<LiteProtocol.MetaWire.Matchmaking.PartyInfo>> LeavePartyAsync(string accessToken, CancellationToken ct = default)
                => Complete(default(MetaCall<LiteProtocol.MetaWire.Matchmaking.PartyInfo>), ct);
            public UniTask<MetaCall<LiteProtocol.MetaWire.Matchmaking.PartyInfo>> GetPartyAsync(string accessToken, CancellationToken ct = default)
                => Complete(default(MetaCall<LiteProtocol.MetaWire.Matchmaking.PartyInfo>), ct);
            public UniTask<MetaCall<LiteProtocol.MetaWire.Matchmaking.MatchTicketStatus>> EnqueueMatchAsync(string accessToken, int modeId, string buildHash, string partyId = null, CancellationToken ct = default)
                => Complete(default(MetaCall<LiteProtocol.MetaWire.Matchmaking.MatchTicketStatus>), ct);
            public UniTask<MetaCall<LiteProtocol.MetaWire.Matchmaking.MatchTicketStatus>> CancelMatchAsync(string accessToken, string ticketId = null, CancellationToken ct = default)
                => Complete(default(MetaCall<LiteProtocol.MetaWire.Matchmaking.MatchTicketStatus>), ct);
            public UniTask<MetaCall<LiteProtocol.MetaWire.Matchmaking.MatchTicketStatus>> PollMatchStatusAsync(string accessToken, CancellationToken ct = default)
                => Complete(default(MetaCall<LiteProtocol.MetaWire.Matchmaking.MatchTicketStatus>), ct);

            private static MetaCall<T> AuthLostCall<T>()
                => MetaCall<T>.Failed(MetaFailure.Rejected(MetaErrorCodes.HttpUnauthorized,
                    MetaErrorCodes.Unauthorized, "令牌失效"));
        }

        private sealed class FakeAccountReentry : IAccountReentry
        {
            public readonly List<string> Reasons = new List<string>();

            public int Calls => Reasons.Count;

            public UniTask<bool> ReturnToLoginAsync(string reason, CancellationToken ct = default)
            {
                Reasons.Add(reason);
                return UniTask.FromResult(true);
            }
        }

        private sealed class FakeBattleLauncher : IBattleLauncher
        {
            public BattleLaunchResult StartLocal(LocalBattleRequest request) => throw new NotSupportedException();

            public UniTask<BattleLaunchResult> EnterRoomAsync(string roomId, CancellationToken ct = default)
                => UniTask.FromResult(BattleLaunchResult.Success(roomId));

            public UniTask<BattleLaunchResult> CreateRoomAsync(int mapId = 0, int expectedPlayers = 0,
                CancellationToken ct = default)
                => UniTask.FromResult(BattleLaunchResult.Success("Room-Create"));

            public UniTask<BattleLaunchResult> CreateTestRoomAsync(int mapId, string roomKey,
                CancellationToken ct = default)
                => UniTask.FromResult(BattleLaunchResult.Success("Room-Create"));

            public BattleLaunchResult EnterWithTicket(string address, string roomId, string ticket)
                => BattleLaunchResult.Success(roomId);
        }

        private sealed class CapturingSink : ILogSink
        {
            public readonly List<string> Messages = new List<string>();

            public void Write(in LogEntry entry) => Messages.Add(entry.Message ?? string.Empty);
        }

        private sealed class DisposeProbe : IDisposable
        {
            public int DisposeCount;

            public void Dispose() => DisposeCount++;
        }

        /// <summary>真实装配：RootScope + 显式依赖 + AccountService + MetaLoginService + 门面 + 票据源。</summary>
        private sealed class AccountRig : IDisposable
        {
            public readonly ClientScope RootScope = new ClientScope("Root");
            public readonly EventBus Events = new EventBus();
            public readonly FakeMetaClient Client;
            public readonly FakeAccountReentry Reentry = new();
            public readonly ClientIdentity Identity;
            public readonly MetaLoginService Login;
            public readonly AccountService Domain;
            public readonly IAccountLogin AccountLogin;
            public readonly LobbyAccountSession LobbyAccount;
            public readonly ILobbyAccountSession Tickets;
            public readonly global::LiteGame.Business.Lobby.Rooms.Logic.LobbySession Facade;
            public readonly IRecordsQuery Records;

            public AccountRig(FakeMetaClient client = null, bool configured = true)
            {
                Client = client ?? new FakeMetaClient();
                Identity = IdentityOf();
                Login = new MetaLoginService(configured ? Client : null, () => DeviceId, ServerUrl, Identity);

                RootScope.Register(Events);
                Events.Subscribe<AccountAuthLostEvent>(evt => Reentry.ReturnToLoginAsync(evt.Reason));
                Domain = new AccountService(RootScope, Login, Events);
                AccountLogin = Domain;
                LobbyAccount = new LobbyAccountSession(configured ? Client : null, Identity, Domain);
                RootScope.Register(Domain);

                Tickets = LobbyAccount;
                Facade = new global::LiteGame.Business.Lobby.Rooms.Logic.LobbySession(Domain, LobbyAccount, new FakeBattleLauncher());
                Records = RecordsModule.CreateQuery(LobbyAccount);
            }

            public bool Login2() => AccountLogin.GuestLoginAsync().GetAwaiter().GetResult().Ok;

            public global::LiteGame.Business.Lobby.Rooms.Logic.Contracts.ILobbyAccountSession RequireAccount()
            {
                global::LiteGame.Business.Lobby.Rooms.Logic.Contracts.ILobbyAccountSession account = LobbyAccount;
                Assert.IsNotNull(account,
                    "登录后账户会话必须可解析（AccountService.Open 直接持有 MetaAccountSession）");
                return account;
            }

            public void Dispose()
            {
                RootScope.Dispose();
            }
        }

        [TestCase(0)] [TestCase(1)] [TestCase(2)] [TestCase(3)]
        public void AuthorizedEndpoint_CancelAndAccountReplacementRejectLateSuccessAnd401(int endpoint)
        {
            using var rig = new AccountRig();
            rig.Domain.Open(AccountId, AccessToken);
            using var preCanceled = new CancellationTokenSource(); preCanceled.Cancel();
            Assert.Throws<OperationCanceledException>(() => Endpoint(rig.LobbyAccount, endpoint, preCanceled.Token).GetAwaiter().GetResult());
            Assert.AreEqual(0, rig.Client.TokenCalls);
            using var lateCancel = new CancellationTokenSource();
            var ready = new UniTaskCompletionSource();
            rig.Client.BeforeReturn = _ => ready.Task;
            var canceled = Endpoint(rig.LobbyAccount, endpoint, lateCancel.Token);
            lateCancel.Cancel(); ready.TrySetResult();
            Assert.Throws<OperationCanceledException>(() => canceled.GetAwaiter().GetResult());
            for (int i = 0; i < 2; i++)
            {
                rig.Client.AuthLost = i == 1;
                ready = new UniTaskCompletionSource();
                var late = Endpoint(rig.LobbyAccount, endpoint, default);
                rig.Domain.Close(AccountCloseReason.Logout);
                rig.Domain.Open("new-" + i, "new-token");
                ready.TrySetResult();
                Assert.AreEqual(NotLoggedInCode, late.GetAwaiter().GetResult());
                Assert.AreEqual("new-" + i, rig.Domain.AccountId);
                Assert.AreEqual(0, rig.Reentry.Calls, "stale 401 must not revoke the replacement account");
            }
            ready = new UniTaskCompletionSource();
            var revoked = Endpoint(rig.LobbyAccount, endpoint, default);
            rig.Domain.Revoke(AccountCloseReason.Logout); ready.TrySetResult();
            Assert.AreEqual(NotLoggedInCode, revoked.GetAwaiter().GetResult());
        }

        private static async UniTask<string> Endpoint(LobbyAccountSession session, int endpoint, CancellationToken ct)
        {
            switch (endpoint)
            {
                case 0: return (await session.ListRoomsAsync(ct)).Failure?.Code ?? "ok";
                case 1: return (await session.RequestJoinTicketAsync("room", ct)).Failure?.Code ?? "ok";
                case 2: return (await session.CreateRoomTicketAsync(0, 0, ct)).Failure?.Code ?? "ok";
                default: return (await session.ListRecordsAsync(20, ct)).Failure?.Code ?? "ok";
            }
        }

        private static ClientIdentity IdentityOf() => new ClientIdentity(
            LiteProtocol.BuildHash.Value, "0.1.0", "WindowsPlayer");

        private static global::LiteGame.Business.Lobby.Rooms.Logic.Http.LobbyAccountSession NewAccountSession(FakeMetaClient client, ClientIdentity identity,
            string accountId, string accessToken, string template = null, string gmKey = null,
            IEventBus events = null)
        {
            var domain = new AccountService(new ClientScope("AccountSessionTest"), events: events);
            if (accountId != null) domain.Open(accountId, accessToken);
            return new global::LiteGame.Business.Lobby.Rooms.Logic.Http.LobbyAccountSession(client, identity, domain, template, gmKey);
        }

        [Test]
        public void 账户域_缺根作用域构造即失败()
        {
            using var root = new ClientScope("Root");
            Assert.Throws<ArgumentNullException>(() => new AccountService(null));
            Assert.AreEqual(0, root.OwnedCount);
        }

        [Test]
        public void 账户域_开合与软关闭经领域事件队列顺序发布()
        {
            using var root = new ClientScope("Root");
            using var events = new EventBus();
            var trail = new List<string>();
            events.Subscribe<AccountOpenedEvent>(e => trail.Add("open:" + e.AccountId));
            events.Subscribe<AccountRevokedEvent>(e => trail.Add("revoke:" + e.AccountId + ":" + e.Reason));
            events.Subscribe<AccountClosedEvent>(e => trail.Add("close:" + e.AccountId + ":" + e.Reason));

            using var domain = new AccountService(root, events: events);
            domain.Open(AccountId, AccessToken);
            domain.Revoke(AccountCloseReason.AuthLost);
            domain.Close(AccountCloseReason.Logout);

            CollectionAssert.AreEqual(
                new[] { "open:" + AccountId, "revoke:" + AccountId + ":AuthLost", "close:" + AccountId + ":Logout" },
                trail);
        }

        [Test]
        public void 配置测试房_建房带模板与口令_未配置则请求体不变()
        {
            var client = new FakeMetaClient();
            global::LiteGame.Business.Lobby.Rooms.Logic.Http.LobbyAccountSession session = NewAccountSession(client, IdentityOf(), AccountId, AccessToken,
                RoomTemplates.TestRoomTemplate, "k-1");

            session.CreateRoomTicketAsync(mapId: 1, expectedPlayers: 2).GetAwaiter().GetResult();

            Assert.AreEqual(RoomTemplates.TestRoomTemplate, client.SeenTemplate, "配置了模板 ⇒ 随建房请求带上");
            Assert.AreEqual("k-1", client.SeenGmKey, "口令同批带上（服务端比对，不匹配 403）");

            var plain = new FakeMetaClient();
            global::LiteGame.Business.Lobby.Rooms.Logic.Http.LobbyAccountSession plainSession = NewAccountSession(plain, IdentityOf(), AccountId, AccessToken);
            plainSession.CreateRoomTicketAsync(mapId: 1, expectedPlayers: 2).GetAwaiter().GetResult();

            Assert.IsNull(plain.SeenTemplate, "未配置 ⇒ 不带 template（普通建房请求体与之前逐字节一致）");
            Assert.IsNull(plain.SeenGmKey);
        }

        [Test]
        public void 显式模板建房_不依赖部署注入_携带地图与口令()
        {
            var client = new FakeMetaClient();
            global::LiteGame.Business.Lobby.Rooms.Logic.Http.LobbyAccountSession session = NewAccountSession(client, IdentityOf(), AccountId, AccessToken);

            MetaCall<JoinTicketInfo> call = session.CreateRoomTicketAsync(
                mapId: 2, expectedPlayers: 0,
                template: RoomTemplates.TestRoomTemplate, gmKey: "k-2").GetAwaiter().GetResult();

            Assert.IsTrue(call.Ok);
            Assert.AreEqual(RoomTemplates.TestRoomTemplate, client.SeenTemplate, "显式入口固定 sandbox");
            Assert.AreEqual("k-2", client.SeenGmKey, "口令随本次请求携带");
            Assert.AreEqual(2, client.SeenMapId, "测试房选图随建房请求盖章");
        }

        [Test]
        public void 未配置_登录取票查询全显性失败_零客户端调用()
        {
            using var rig = new AccountRig(new FakeMetaClient(), configured: false);

            Assert.IsFalse(rig.Login2(), "未配置：登录显性失败");
            Assert.AreEqual("entry.not-configured", rig.Login.GuestLoginAsync().GetAwaiter().GetResult().Failure.Code);

            MetaCall<JoinTicketInfo> enter = rig.Tickets.RequestJoinTicketAsync("").GetAwaiter().GetResult();
            Assert.IsFalse(enter.Ok);
            Assert.AreEqual("entry.not-configured", enter.Failure.Code, "失败优先级：NotConfigured > NotLoggedIn");

            MetaCall<JoinTicketInfo> create = rig.Tickets.CreateRoomTicketAsync().GetAwaiter().GetResult();
            Assert.IsFalse(create.Ok);
            Assert.AreEqual("entry.not-configured", create.Failure.Code);

            MetaCall<IReadOnlyList<MetaRecordRow>> records = rig.Records.ListRecordsAsync().GetAwaiter().GetResult();
            Assert.IsFalse(records.Ok, "未配置：战绩查询同样显性失败");
            Assert.AreEqual("entry.not-configured", records.Reason, "失败优先级：NotConfigured > NotLoggedIn");

            Assert.AreEqual(0, rig.Client.TicketCalls, "fail-closed：未配置不得发任何票据请求");
            Assert.AreEqual(0, rig.Client.CreateRoomCalls, "fail-closed：未配置不得发任何建房请求");
            Assert.AreEqual(0, rig.Client.ListRoomsCalls + rig.Client.ListRecordsCalls,
                "fail-closed：未配置不得发任何查询请求");
        }

        [Test]
        public void 登录成功_缓存账号_设备标识直达客户端()
        {
            using var rig = new AccountRig();

            Assert.IsTrue(rig.Login2(), "登录成功");
            Assert.AreEqual(AccountId, rig.Facade.AccountId, "登录态缓存——页面据此显示");
            Assert.AreEqual(DeviceId, rig.Client.SeenDeviceId, "设备标识经注入直达客户端（get-or-create 幂等键）");
        }

        [Test]
        public void 未登录_取票与建房取票被拒_零票据调用()
        {
            var client = new FakeMetaClient();
            global::LiteGame.Business.Lobby.Rooms.Logic.Http.LobbyAccountSession session = NewAccountSession(client, IdentityOf(), null, null);

            MetaCall<JoinTicketInfo> enter = session.RequestJoinTicketAsync("Room-A").GetAwaiter().GetResult();
            Assert.IsFalse(enter.Ok);
            Assert.AreEqual(NotLoggedInCode, enter.Failure.Code);

            MetaCall<JoinTicketInfo> create = session.CreateRoomTicketAsync().GetAwaiter().GetResult();
            Assert.IsFalse(create.Ok);
            Assert.AreEqual(NotLoggedInCode, create.Failure.Code);

            Assert.AreEqual(0, client.TicketCalls, "门禁在客户端调用之前——不浪费一次签发");
            Assert.AreEqual(0, client.CreateRoomCalls, "门禁在客户端调用之前——不浪费一次建房");
        }

        [Test]
        public void 换票成功_返回票据事实_版本与房号原样()
        {
            var client = new FakeMetaClient();
            global::LiteGame.Business.Lobby.Rooms.Logic.Http.LobbyAccountSession session = NewAccountSession(client, IdentityOf(), AccountId, AccessToken);

            MetaCall<JoinTicketInfo> call = session.RequestJoinTicketAsync("Room-A").GetAwaiter().GetResult();

            Assert.IsTrue(call.Ok);
            Assert.AreEqual(LiteProtocol.BuildHash.Value, client.SeenBuildHash, "版本准入随票——两端同源常量");
            Assert.AreEqual("Room-A", client.SeenRoomId);
            Assert.AreEqual("Room-A", call.Value.RoomId, "票据房号原样透传");
            Assert.AreEqual("tkt-1", call.Value.Ticket, "票据串只返回事实");
            Assert.AreEqual(1, client.TicketCalls);
        }

        [Test]
        public void 创建房间_服务端出号_透传版本与默认参数()
        {
            var client = new FakeMetaClient();
            global::LiteGame.Business.Lobby.Rooms.Logic.Http.LobbyAccountSession session = NewAccountSession(client, IdentityOf(), AccountId, AccessToken);

            MetaCall<JoinTicketInfo> call = session.CreateRoomTicketAsync().GetAwaiter().GetResult();

            Assert.IsTrue(call.Ok);
            Assert.AreEqual(1, client.CreateRoomCalls, "创建房间走客户端 create-room（客户端不发明房号）");
            Assert.AreEqual(LiteProtocol.BuildHash.Value, client.SeenBuildHash, "版本准入随创建——两端同源常量");
            Assert.AreEqual(0, client.SeenMapId, "未指定地图行键 = 0（宿主默认图）");
            Assert.AreEqual(0, client.SeenExpectedPlayers, "未指定期望人数 = 0（按房间模板）");
            Assert.AreEqual("R-NEW001", call.Value.RoomId, "房号 = 服务端出号（响应透传）");
        }

        [Test]
        public void 创建房间_带地图行键_原样透传给客户端()
        {
            var client = new FakeMetaClient();
            global::LiteGame.Business.Lobby.Rooms.Logic.Http.LobbyAccountSession session = NewAccountSession(client, IdentityOf(), AccountId, AccessToken);

            MetaCall<JoinTicketInfo> call = session.CreateRoomTicketAsync(mapId: 2).GetAwaiter().GetResult();

            Assert.IsTrue(call.Ok);
            Assert.AreEqual(2, client.SeenMapId, "请求地图行键原样透传");
            Assert.AreEqual(1, client.CreateRoomCalls);
        }

        [Test]
        public void 创建房间_带期望人数_原样透传给客户端()
        {
            var client = new FakeMetaClient();
            global::LiteGame.Business.Lobby.Rooms.Logic.Http.LobbyAccountSession session = NewAccountSession(client, IdentityOf(), AccountId, AccessToken);

            MetaCall<JoinTicketInfo> call = session.CreateRoomTicketAsync(mapId: 1, expectedPlayers: 4)
                .GetAwaiter().GetResult();

            Assert.IsTrue(call.Ok);
            Assert.AreEqual(1, client.SeenMapId, "请求地图行键原样透传");
            Assert.AreEqual(4, client.SeenExpectedPlayers, "请求期望人数原样透传");
            Assert.AreEqual(1, client.CreateRoomCalls);
        }

        [Test]
        public void 未登录_创建房间被拒_零create调用()
        {
            var client = new FakeMetaClient();
            global::LiteGame.Business.Lobby.Rooms.Logic.Http.LobbyAccountSession session = NewAccountSession(client, IdentityOf(), null, null);

            MetaCall<JoinTicketInfo> call = session.CreateRoomTicketAsync().GetAwaiter().GetResult();

            Assert.IsFalse(call.Ok);
            Assert.AreEqual(NotLoggedInCode, call.Failure.Code);
            Assert.AreEqual(0, client.CreateRoomCalls, "门禁在客户端调用之前");
        }

        [Test]
        public void 预取消_取票与建房取票均零HTTP()
        {
            var client = new FakeMetaClient();
            global::LiteGame.Business.Lobby.Rooms.Logic.Http.LobbyAccountSession session = NewAccountSession(client, IdentityOf(), AccountId, AccessToken);
            using var cts = new CancellationTokenSource();
            cts.Cancel();

            Assert.Throws<OperationCanceledException>(() =>
                session.RequestJoinTicketAsync("Room-A", cts.Token).GetAwaiter().GetResult());
            Assert.Throws<OperationCanceledException>(() =>
                session.CreateRoomTicketAsync(1, 2, cts.Token).GetAwaiter().GetResult());

            Assert.AreEqual(0, client.TicketCalls, "预取消不得发取票 HTTP");
            Assert.AreEqual(0, client.CreateRoomCalls, "预取消不得发建房 HTTP");
        }

        [Test]
        public void 取票与建房取票_传递caller的token给IMetaClient()
        {
            var client = new FakeMetaClient();
            global::LiteGame.Business.Lobby.Rooms.Logic.Http.LobbyAccountSession session = NewAccountSession(client, IdentityOf(), AccountId, AccessToken);
            using var cts = new CancellationTokenSource();

            session.RequestJoinTicketAsync("Room-A", cts.Token).GetAwaiter().GetResult();
            session.CreateRoomTicketAsync(1, 2, cts.Token).GetAwaiter().GetResult();

            Assert.AreEqual(cts.Token, client.SeenTicketToken, "取票 token 必须是 caller 的原 token");
            Assert.AreEqual(cts.Token, client.SeenCreateToken, "建房 token 必须是 caller 的原 token");
            Assert.IsTrue(client.SeenTicketToken.CanBeCanceled, "可取消 token 不得被替换成 None");
        }

        [Test]
        public void 传输工厂_envelope注入优先_非法键fail_fast抛()
        {
            var good = new MetaEntryConfig { EnvelopeKeyBase64 = Convert.ToBase64String(new byte[32]) };
            Assert.DoesNotThrow(() => BattleTransportFactory.CreateTransport(good),
                "合法 32 字节 Base64 键可构造信封传输");

            var bad = new MetaEntryConfig { EnvelopeKeyBase64 = "not-base64!!" };
            Assert.Throws<FormatException>(() => BattleTransportFactory.CreateTransport(bad),
                "非法键当场抛（Convert.FromBase64String）——密钥配错不得静默回落环境变量");
        }

        // ---- 账户域生命周期（真实 RootScope / 根容器 / AccountService / 门面）----

        [Test]
        public void 登录开域_直接持有账户会话与作用域()
        {
            using var rig = new AccountRig();

            Assert.IsTrue(rig.Login2(), "登录成功（前置）");

            Assert.IsTrue(rig.Domain.IsOpen, "登录成功必须开启账户域");
            Assert.AreEqual(AccountId, rig.Domain.AccountId, "账户域持 AccountId");
            Assert.IsNotNull(rig.Domain.Scope, "账户域必须有独立资源域（ClientScope）");
            Assert.AreEqual("Account", rig.Domain.Scope.Name, "账户域作用域名 = Account");
            Assert.IsFalse(rig.Domain.Scope.IsDisposed, "开启期不得释放");
            Assert.IsTrue(rig.LobbyAccount.IsLoggedIn, "每账户会话持令牌");
        }

        [Test]
        public void 登出关域_旧scope释放_账户会话清空()
        {
            using var rig = new AccountRig();
            Assert.IsTrue(rig.Login2(), "登录成功（前置）");
            ClientScope scope = rig.Domain.Scope;
            Assert.IsNotNull(scope, "登录后账户域作用域非空（前置）");

            rig.Domain.Close(AccountCloseReason.Logout);

            Assert.IsFalse(rig.Domain.IsOpen, "登出必须关闭账户域");
            Assert.IsTrue(scope.IsDisposed, "旧资源域必须释放");
            Assert.AreEqual(0, scope.OwnedCount, "旧资源域登记项清零");
            Assert.IsTrue(rig.Domain.Scope == null || rig.Domain.Scope.IsDisposed, "关闭后不暴露活作用域");
            Assert.IsFalse(rig.LobbyAccount.IsLoggedIn, "关闭后不暴露可用会话");
        }

        [Test]
        public void 重登_旧域释放恰一次_新scope不等()
        {
            using var rig = new AccountRig();
            Assert.IsTrue(rig.Login2(), "首次登录（前置）");
            ClientScope first = rig.Domain.Scope;
            Assert.IsNotNull(first, "首次登录后作用域非空（前置）");
            var probe = new DisposeProbe();
            first.Register(probe);

            Assert.IsTrue(rig.Login2(), "重登（前置）");

            Assert.AreEqual(1, probe.DisposeCount, "旧域资源恰好释放一次（不重复释放）");
            Assert.IsTrue(first.IsDisposed, "旧域已释放");
            Assert.IsNotNull(rig.Domain.Scope, "新域已开启");
            Assert.AreNotSame(first, rig.Domain.Scope, "重登必须换新作用域（不复用死域）");
            Assert.IsFalse(rig.Domain.Scope.IsDisposed);
            Assert.AreEqual(AccountId, rig.Domain.AccountId);
        }

        [Test]
        public void Revoke后仍可Close_Close幂等()
        {
            using var rig = new AccountRig();
            Assert.IsTrue(rig.Login2(), "登录成功（前置）");
            ClientScope scope = rig.Domain.Scope;
            Assert.IsNotNull(scope, "登录后作用域非空（前置）");
            var probe = new DisposeProbe();
            scope.Register(probe);

            rig.Domain.Revoke(AccountCloseReason.AuthLost);

            Assert.IsFalse(rig.Domain.IsOpen, "软关闭立即标记未登录（拒绝新请求）");
            Assert.IsFalse(scope.IsDisposed, "软关闭不得释放账户域（硬释放延后到 Match 清理完成）");
            Assert.AreEqual(0, probe.DisposeCount, "软关闭不得释放域内资源");

            rig.Domain.Close(AccountCloseReason.Logout);
            Assert.IsTrue(scope.IsDisposed, "软关闭后仍可硬释放");
            Assert.AreEqual(1, probe.DisposeCount);

            Assert.DoesNotThrow(() => rig.Domain.Close(AccountCloseReason.Logout), "Close 幂等");
            Assert.DoesNotThrow(() => rig.Domain.Revoke(AccountCloseReason.Shutdown), "Revoke 幂等");
            Assert.AreEqual(1, probe.DisposeCount, "重复关闭不得重复释放");
        }

        [Test]
        public void Open失败_不留半开域_可重登()
        {
            using var rig = new AccountRig();

            Assert.Throws<ArgumentNullException>(() => rig.Domain.Open(null, AccessToken),
                "缺 AccountId = 程序员错误，构造即失败");

            Assert.IsFalse(rig.Domain.IsOpen, "Open 失败不得留下半开域");
            Assert.IsTrue(rig.Domain.Scope == null || rig.Domain.Scope.IsDisposed, "失败不留活作用域");
            Assert.IsTrue(string.IsNullOrEmpty(rig.Domain.AccountId), "失败不留账户会话");

            Assert.IsTrue(rig.Login2(), "失败后仍可重新登录");
            Assert.IsTrue(rig.Domain.IsOpen);
        }

        [Test]
        public void 门面切换_登录读新会话_登出读NotLoggedIn_旧会话不可读()
        {
            using var rig = new AccountRig();
            Assert.IsTrue(rig.Login2(), "登录成功（前置）");
            global::LiteGame.Business.Lobby.Rooms.Logic.Contracts.ILobbyAccountSession old = rig.RequireAccount();
            global::LiteGame.Business.Lobby.Rooms.Logic.LobbySession facade = rig.Facade;

            Assert.AreEqual(AccountId, facade.AccountId, "门面读当前账户");
            Assert.IsTrue(facade.ListRoomsAsync().GetAwaiter().GetResult().Ok, "登录后房间列表可读");

            rig.Domain.Close(AccountCloseReason.Logout);

            Assert.IsTrue(string.IsNullOrEmpty(facade.AccountId), "登出后门面读不到旧账号");
            MetaCall<IReadOnlyList<MetaRoomRow>> rooms = facade.ListRoomsAsync().GetAwaiter().GetResult();
            Assert.IsFalse(rooms.Ok, "登出后门面读 NotLoggedIn");
            Assert.AreEqual(NotLoggedInCode, rooms.Reason, "失败码单源（不复制字符串）");
            Assert.AreSame(facade, rig.Facade, "页面持同一门面（不重建）");

            Assert.IsFalse(old.IsLoggedIn, "旧会话已失效（不可再读）");
            int callsBefore = rig.Client.ListRoomsCalls;
            MetaCall<IReadOnlyList<LobbyInstanceView>> stale = old.ListRoomsAsync().GetAwaiter().GetResult();
            Assert.IsFalse(stale.Ok, "旧会话调用必须被拒");
            Assert.AreEqual(NotLoggedInCode, stale.Failure.Code);
            Assert.AreEqual(callsBefore, rig.Client.ListRoomsCalls, "旧会话失效后不得再发令牌请求");
        }

        [Test]
        public void 令牌不进日志_公开端口无令牌成员()
        {
            var sink = new CapturingSink();
            Log.SetSink(sink);
            try
            {
                using var rig = new AccountRig();
                Assert.IsTrue(rig.Login2(), "登录成功（前置）");
                rig.Facade.ListRoomsAsync().GetAwaiter().GetResult();
                rig.RequireAccount().RequestJoinTicketAsync("Room-A").GetAwaiter().GetResult();
            }
            finally
            {
                Log.SetSink(null);
            }

            Assert.IsFalse(sink.Messages.Any(m => m.IndexOf(AccessToken, StringComparison.Ordinal) >= 0),
                "令牌不得进日志出口（Log.SetSink）");

            foreach (Type port in new[] { typeof(IAccountService), typeof(global::LiteGame.Business.Lobby.Rooms.Logic.Contracts.ILobbyAccountSession), typeof(global::LiteGame.Business.Lobby.Rooms.Logic.Contracts.ILobbySession) })
            {
                foreach (MemberInfo member in port.GetMembers(BindingFlags.Public | BindingFlags.Instance))
                {
                    string name = member.Name.ToLowerInvariant();
                    Assert.IsFalse(name.Contains("token") || name.Contains("secret") || name.Contains("password"),
                        port.Name + " 公开成员不得暴露令牌面：" + member.Name);
                }
            }
        }

        [UnityTest]
        public System.Collections.IEnumerator 四调用点401_各调度一次_不自拆()
        {
            using var rig = new AccountRig();
            global::LiteGame.Business.Lobby.Rooms.Logic.Http.LobbyAccountSession session = NewAccountSession(rig.Client, rig.Identity, AccountId, AccessToken,
                events: rig.Events);
            rig.Client.AuthLost = true;

            UniTask<MetaCall<IReadOnlyList<LobbyInstanceView>>> t1 = session.ListRoomsAsync();
            UniTask<MetaCall<JoinTicketInfo>> t2 = session.RequestJoinTicketAsync("Room-A");
            UniTask<MetaCall<JoinTicketInfo>> t3 = session.CreateRoomTicketAsync();
            UniTask<MetaCall<IReadOnlyList<MatchRecordInfo>>> t4 = session.ListRecordsAsync(20);

            for (int i = 0; i < 240; i++)
            {
                if (!t1.Status.Equals(UniTaskStatus.Pending) && !t2.Status.Equals(UniTaskStatus.Pending)
                    && !t3.Status.Equals(UniTaskStatus.Pending) && !t4.Status.Equals(UniTaskStatus.Pending)
                    && rig.Reentry.Calls >= 4)
                {
                    break;
                }
                yield return null;
            }

            Assert.AreNotEqual(UniTaskStatus.Pending, t1.Status, "ListRooms 401 未收口");
            Assert.AreNotEqual(UniTaskStatus.Pending, t2.Status, "取票 401 未收口");
            Assert.AreNotEqual(UniTaskStatus.Pending, t3.Status, "建房 401 未收口");
            Assert.AreNotEqual(UniTaskStatus.Pending, t4.Status, "战绩 401 未收口");

            MetaCall<IReadOnlyList<LobbyInstanceView>> rooms = t1.GetAwaiter().GetResult();
            MetaCall<JoinTicketInfo> ticket = t2.GetAwaiter().GetResult();
            MetaCall<JoinTicketInfo> created = t3.GetAwaiter().GetResult();
            MetaCall<IReadOnlyList<MatchRecordInfo>> records = t4.GetAwaiter().GetResult();

            Assert.AreEqual(4, rig.Reentry.Calls, "四个令牌调用点各调度一次账号重入（不自拆、不递归）");
            Assert.AreEqual(4, rig.Client.TokenCalls, "每调用点一次令牌请求（不重放）");
            Assert.IsFalse(rooms.Ok, "ListRooms 401 返回失败结果");
            Assert.IsFalse(ticket.Ok, "取票 401 返回失败结果");
            Assert.IsFalse(created.Ok, "建房 401 返回失败结果");
            Assert.IsFalse(records.Ok, "战绩 401 返回失败结果");
            Assert.AreEqual(MetaErrorCodes.Unauthorized, rooms.Failure.Code, "401 失败载荷保持 auth.unauthorized 判据");
        }

        [Test]
        public void 账户域登记根作用域_根作用域释放即关域()
        {
            // 联机入口已迁入线性组合根（B1b）：账户域在 BuildMeta 内建、登记进**根作用域**——
            // 本用例钉住该形态依赖的唯一框架契约：根作用域释放 = 账户域被兜底关闭。
            var rootScope = new ClientScope("Root");
            var domain = new AccountService(rootScope);
            rootScope.Register(domain);

            domain.Open(AccountId, AccessToken);
            Assert.IsTrue(domain.IsOpen, "登录开域（前置）");

            rootScope.Dispose();
            Assert.IsFalse(domain.IsOpen, "根作用域释放必须关闭账户域（ForceReleaseRoot 兜底语义）");

        }
    }
}
