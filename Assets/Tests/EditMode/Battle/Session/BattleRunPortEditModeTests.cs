using LiteGame.Battle.Session.Logic.Contracts;
using LiteGame.Battle.Session.Online.Logic;
using LiteGame.Battle.Session.Online.Logic.Contracts;
using LiteGame.Battle.Session.Online.Logic.Diagnostics;
using LiteGame.Battle.Session.Online.Logic.Network;
using LiteCodec;
using LiteSim.Combat.Config;
using LiteSim.Combat;
using LiteSim.Determinism;
using LiteSim.Map;
using System;
using System.Collections.Generic;
using System.Threading;
using Cysharp.Threading.Tasks;
using Google.Protobuf;
using LiteFramework;
using LiteNet;
using LiteProtocol.Proto;
using LiteProtocol;
using LiteNet.Transport;
using LiteSim;
using LiteTesting;
using NUnit.Framework;
using LiteGame.Battle.World.View;
using LiteGame.Battle.Session;
using LiteFramework.Core.Event;
using LiteFramework.Core.Scope;


namespace LiteGame.Tests.EditMode
{
    /// <summary>
    /// 对局运行端口（<see cref="IBattleRun"/>）直接验收：StartGame 早到/Ended 早到、终局原因映射、 Leave 幂等、Dispose 不触发 Ended、视图挂载/拆除。
    /// </summary>
    public sealed class BattleRunPortEditModeTests
    {
        private const string Host = "127.0.0.1";
        private const int Port = 17777;
        private const string RoomId = "Room-Run";
        private const string Token = "c2-dev-token";

        /// <summary>对局上下文开局读装载实例（<see cref="CombatConfigPort.Loaded"/> 受发布闸门把守）——
        /// 本 fixture 用默认值发布；未发布态断言归 L1（复位口只对 L1 开放）。</summary>
        [SetUp]
        public void PublishCombatValues()
        {
            CombatConfigPort.Publish(CombatConfig.Default);
        }

        private sealed class FakeClientTransport : IClientTransport
        {
            public bool Connected { get; private set; }
            public event Action OnConnected;
            public event Action<ArraySegment<byte>, bool> OnData;
            public event Action OnDisconnected;

            public void Connect(string address, int port)
            {
                Connected = true;
                OnConnected?.Invoke();
            }

            public void Disconnect()
            {
                if (!Connected) return;
                Connected = false;
                OnDisconnected?.Invoke();
            }

            public void TickIncoming() { }
            public void TickOutgoing() { }
            public void Send(ArraySegment<byte> data, bool reliable) { }
            public void Dispose() => Disconnect();

            public void Deliver(IMessage message, PacketType type)
                => OnData?.Invoke(new ArraySegment<byte>(PacketCodec.Encode(type, message)), true);
        }

        private sealed class FakeViewGroup : IBattleViewGroup, IBattleViewAttachment
        {
            public bool Attached;
            public bool Disposed;
            public UniTask LoadAsync(CancellationToken ct) => UniTask.CompletedTask;
            public void Attach(BattleContext context, Action openBattleMenu = null) => Attached = true;
            public void Tick(float elapseSeconds) { }
            public void TickPreSample() { }
            public void Dispose() => Disposed = true;
        }

        private sealed class RunFixture : IDisposable
        {
            public readonly ClientScope Account;
            public readonly FakeClientTransport Transport;
            public readonly BattleClient Battle;
            public readonly BattleContext Context;
            public readonly BattleSession Run;

            public RunFixture()
            {
                Account = new ClientScope("Account");
                Transport = new FakeClientTransport();
                Battle = new BattleClient(Host, Port, RoomId, Token, LiteProtocol.BuildHash.Value, Transport);
                Account.Register(Battle);        // 传输/客户端随 Account Scope 释放（测试不靠 GC）
                Context = new BattleContext(Battle, Account, new BattleLogContext(), map: GreyboxMap());
                var events = new EventBus();
                var match = new BattleDomain(Context, events);
                Run = new BattleSession(match);
            }

            public void DeliverJoinAck()
                => Transport.Deliver(new JoinAck { PlayerId = 1, ReconnectToken = "ticket-1" }, PacketType.JoinAck);

            public void DeliverStartGame()
                => Transport.Deliver(new StartGame
                {
                    Seed = 1,
                    ConfigHash = CombatConfigDigest.WithTestRules(0u, false, false),
                    Frame = 0,
                }, PacketType.StartGame);

            public void Dispose()
            {
                Run.Dispose();
                Context.Dispose();
                Account.Dispose();
            }
        }

        [Test]
        [Category(TestCategory.Contract)]
        public void StartGame早到_等待端口立即返回true()
        {
            using var f = new RunFixture();
            f.DeliverJoinAck();
            f.DeliverStartGame();

            Assert.IsTrue(f.Run.HasStarted);
            Assert.IsTrue(f.Run.WaitStartedOrEndedAsync(CancellationToken.None).GetAwaiter().GetResult());
            Assert.IsFalse(f.Run.Outcome.HasValue);
        }

        [Test]
        [Category(TestCategory.Contract)]
        public void 等待挂起后StartGame到达_唤醒返回true()
        {
            using var f = new RunFixture();
            f.DeliverJoinAck();

            var waiting = f.Run.WaitStartedOrEndedAsync(CancellationToken.None);
            f.DeliverStartGame();              // 订阅已挂起后再到：必须唤醒而非只在早到路径成立

            Assert.IsTrue(waiting.GetAwaiter().GetResult());
            Assert.IsTrue(f.Run.HasStarted);
        }

        [Test]
        [Category(TestCategory.Contract)]
        public void 等待挂起后Ended到达_唤醒返回false()
        {
            using var f = new RunFixture();

            var waiting = f.Run.WaitStartedOrEndedAsync(CancellationToken.None);
            f.Run.Leave();

            Assert.IsFalse(waiting.GetAwaiter().GetResult());
            Assert.AreEqual(BattleRunOutcome.Leave, f.Run.Outcome);
        }

        [Test]
        [Category(TestCategory.Contract)]
        public void 等待取消_抛取消异常()
        {
            using var f = new RunFixture();
            using var cts = new CancellationTokenSource();

            var waiting = f.Run.WaitStartedOrEndedAsync(cts.Token);
            cts.Cancel();

            Assert.Throws<OperationCanceledException>(() => waiting.GetAwaiter().GetResult());
        }

        [Test]
        [Category(TestCategory.Contract)]
        public void Ended早到_等待端口返回false且映射Leave()
        {
            using var f = new RunFixture();
            int ended = 0;
            f.Run.Ended += _ => ended++;

            f.Run.Leave();
            f.Run.Leave();                       // 幂等：终局只发生一次

            Assert.AreEqual(BattleRunOutcome.Leave, f.Run.Outcome);
            Assert.AreEqual(1, ended, "Ended 恰好一次");
            Assert.IsFalse(f.Run.WaitStartedOrEndedAsync(CancellationToken.None).GetAwaiter().GetResult());
        }

        [Test]
        [Category(TestCategory.Contract)]
        public void Dispose不触发Ended()
        {
            var f = new RunFixture();
            int ended = 0;
            f.Run.Ended += _ => ended++;
            f.Run.Dispose();

            Assert.AreEqual(0, ended, "清理不是结束——Dispose 不得触发 Ended");
            f.Context.Dispose();
            f.Account.Dispose();
        }

        [Test]
        [Category(TestCategory.Contract)]
        public void 视图挂载与拆除_归运行端口()
        {
            using var f = new RunFixture();
            var view = new FakeViewGroup();

            f.Run.AttachView(view);
            f.Run.ActivateView();
            Assert.IsTrue(view.Attached, "ActivateView 把已挂视图接到上下文");

            f.Run.DetachView();
            Assert.IsTrue(view.Disposed, "DetachView 逆序拆视图");
            Assert.IsNull(f.Run.View);
        }

        private sealed class ThrowingIdentity : global::LiteGame.Battle.Session.Online.Logic.Identity.IMatchIdentity
        {
            public int Calls;
            public readonly InvalidOperationException Failure = new InvalidOperationException("identity failed");
            public uint ConfigDigestBase => 0;
            public uint Compute(bool noDeath, bool infiniteAmmo) { Calls++; throw Failure; }
        }

        [Test]
        public void 迟到StartGame构造失败_回滚全部网络订阅()
        {
            using var scope = new ClientScope("Match");
            using var battle = new SubscriptionProbe();
            var identity = new ThrowingIdentity();
            Assert.AreSame(identity.Failure, Assert.Throws<InvalidOperationException>(() =>
                new BattleContext(battle, scope, new BattleLogContext(), map: GreyboxMap(), matchIdentity: identity)));
            Assert.AreEqual(1, identity.Calls);
            // 失败对象若仍订阅，新开局会再次进入同一身份口并抛异常。
            Assert.DoesNotThrow(() => battle.Deliver(new StartGame { Seed = 2 }));
            Assert.AreEqual(1, identity.Calls, "构造失败的上下文不得残留 OnStartGame 订阅");
            Assert.IsNull(battle.StartGameCallbacks, nameof(IBattleClient.StartGameReceived));
            Assert.IsNull(battle.SnapshotCallbacks, nameof(IBattleClient.SnapshotReceived));
            Assert.IsNull(battle.CombatCallbacks, nameof(IBattleClient.CombatEventsReceived));
            Assert.IsNull(battle.EndedCallbacks, nameof(IBattleClient.MatchEndedReceived));
            Assert.IsNull(battle.ReconnectCallbacks, nameof(IBattleClient.ReconnectResponseReceived));
            Assert.IsNull(battle.PhaseCallbacks, nameof(IBattleClient.PhaseChanged));
        }

        private sealed class SubscriptionProbe : IBattleClient
        {
            public LiteGame.Battle.Session.Online.Logic.Network.Session.ClientSessionPhase Phase => default;
            public bool Connected => true;
            public LiteNet.Quality.NetworkQuality Quality => default;
            public bool IsOwner => false;
            public int PlayerId => 1;
            public int MapId => 0;
            public int ExpectedPlayers => 0;
            public RoomSeats Seats => default;
            public bool HasStarted => true;
            public StartGame StartGame { get; } = new StartGame { Seed = 1 };
            public MatchEnded MatchResult => null;
            public int SnapshotHz => 0;
            public int LastSnapshotFrame => 0;

            public event Action<JoinAck> JoinAcknowledged { add { } remove { } }
            public event Action<StartMatchResponse> StartMatchDenied { add { } remove { } }
            public event Action<OwnerChanged> OwnerChanged { add { } remove { } }
            public event Action<RoomSeats> RoomSeatsChanged { add { } remove { } }
            public event Action<StartGame> StartGameReceived;
            public event Action<ArraySegment<byte>> SnapshotReceived;
            public event Action<CombatEventBatch> CombatEventsReceived;
            public event Action<MatchEnded> MatchEndedReceived;
            public event Action<ReconnectResponse> ReconnectResponseReceived;
            public event Action<LiteGame.Battle.Session.Online.Logic.Network.Session.ClientSessionPhase, LiteGame.Battle.Session.Online.Logic.Network.Session.ClientSessionPhase> PhaseChanged;

            public Delegate StartGameCallbacks => StartGameReceived;
            public Delegate SnapshotCallbacks => SnapshotReceived;
            public Delegate CombatCallbacks => CombatEventsReceived;
            public Delegate EndedCallbacks => MatchEndedReceived;
            public Delegate ReconnectCallbacks => ReconnectResponseReceived;
            public Delegate PhaseCallbacks => PhaseChanged;
            public void Deliver(StartGame start) => StartGameReceived?.Invoke(start);

            public void SendInput(int frame, in LiteSim.Input.SimInputFrame input, int viewFrame) { }
            public void SendMismatch(int frame) { }
            public bool CompleteRestore() => false;
            public void SendLeave() { }
            public void TickIncoming() { }
            public void TickOutgoing() { }
            public void SendStartMatchRequest() { }
            public bool BeginReconnect() => false;
            public void Disconnect() { }
            public void Dispose() { }
        }

        private static MapData GreyboxMap()
        {
            var obstacles = new MapObstacle[5];
            obstacles[0] = new MapObstacle { Kind = MapObstacleKind.Box, Center = new SimVector3(0f, 0f, -69f), HalfX = 70f, HalfZ = 1f, Height = 20f };
            obstacles[1] = new MapObstacle { Kind = MapObstacleKind.Box, Center = new SimVector3(0f, 0f, 69f), HalfX = 70f, HalfZ = 1f, Height = 20f };
            obstacles[2] = new MapObstacle { Kind = MapObstacleKind.Box, Center = new SimVector3(-69f, 0f, 0f), HalfX = 1f, HalfZ = 70f, Height = 20f };
            obstacles[3] = new MapObstacle { Kind = MapObstacleKind.Box, Center = new SimVector3(69f, 0f, 0f), HalfX = 1f, HalfZ = 70f, Height = 20f };
            obstacles[4] = new MapObstacle { Kind = MapObstacleKind.Box, Center = new SimVector3(5f, 0f, 0f), HalfX = 0.5f, HalfZ = 0.5f, Height = 1f };
            var spawns = new SimVector3[MapData.MaxSpawnPoints];
            for (int i = 0; i < spawns.Length; i++)
                spawns[i] = new SimVector3(((i % 4) - 1.5f) * 10f, 0f, ((i / 4) - 1.5f) * 10f);
            return MapBuilder.Build(0f, 100f, 100f, obstacles, obstacles.Length, spawns, spawns.Length);
        }
    }
}
