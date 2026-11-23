using LiteGame.Battle.Session.Local.Logic.Contracts;
using LiteGame.Battle.Session.Logic;
using LiteGame.Battle.Session.Logic.Contracts;
using LiteGame.Battle.Session.Online.Logic;
using LiteGame.Battle.Session.Online.Logic.Contracts;
using LiteGame.Battle.Session.Online.Logic.Diagnostics;
using LiteGame.Battle.Session.Online.Logic.Network;
using LiteCodec;
using LiteSim.Combat.Config;
using System;
using System.Collections.Generic;
using System.Threading;
using System.Runtime.CompilerServices;
using Cysharp.Threading.Tasks;
using Google.Protobuf;
using LiteFramework;
using LiteGame.Battle.Session;
using LiteGame.Battle.World.View;
using LiteGame.Battle.Dev.Session;
using LiteGame.Battle.Dev;
using LiteGame.Battle.Dev.Diagnostics;
using LiteNet.Transport;
using LiteSim;
using LiteSim.Combat;
using LiteSim.Determinism;
using LiteSim.Map;
using LiteProtocol;
using LiteProtocol.Proto;
using NUnit.Framework;
using LiteGame.App.Composition.Development;
using LiteGame.App.Contracts.BattleLifecycle;
using LiteFramework.Core.Event;
using LiteFramework.Core.Scope;
using LiteSim.Match;



namespace LiteGame.Tests.EditMode.Battle.Session
{
    public sealed class BattleSessionLifetimeEditModeTests
    {
        [Test]
        public void CleanupAttemptsAllInOrder_ThrowingDataAndLoggerCannotReplaceOriginalStack()
        {
            var calls = new List<int>();
            var original = new ThrowingDataException();
            var cleanup = new BattleCleanup();
            var previous = LiteFramework.Core.Logging.Log.Current;
            var log = new LiteFramework.Core.Logging.LogService();
            log.SetHelper(new ThrowingLog());
            LiteFramework.Core.Logging.Log.Install(log);
            try
            {
                cleanup.Try(() => { calls.Add(1); ThrowCleanupFailure(original); }, "first");
                cleanup.Try(() => { calls.Add(2); throw new ApplicationException("later"); }, "later");
                cleanup.Try(() => calls.Add(3), "last");
                var actual = Assert.Throws<ThrowingDataException>(cleanup.ThrowIfFailed);
                Assert.AreSame(original, actual);
                Assert.That(actual.StackTrace, Does.Contain(nameof(ThrowCleanupFailure)));
                CollectionAssert.AreEqual(new[] { 1, 2, 3 }, calls);
            }
            finally { LiteFramework.Core.Logging.Log.Install(previous); }
        }

        private sealed class ThrowingDataException : Exception
        {
            public override System.Collections.IDictionary Data => throw new ApplicationException("data unavailable");
        }

        private sealed class ThrowingLog : LiteFramework.Core.Logging.ILogHelper
        {
            public void Log(LiteFramework.Core.Logging.LogLevel level, string message) => throw new ApplicationException("logger failed");
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static void ThrowCleanupFailure(Exception failure) { if (failure != null) throw failure; }

        private sealed class Transport : IClientTransport
        {
            public bool Connected { get; private set; }
            public event Action OnConnected;
            public event Action<ArraySegment<byte>, bool> OnData;
            public event Action OnDisconnected;
            public void Connect(string address, int port) { Connected = true; OnConnected?.Invoke(); }
            public void Disconnect() { if (!Connected) return; Connected = false; OnDisconnected?.Invoke(); }
            public void TickIncoming() { }
            public void TickOutgoing() { }
            public void Send(ArraySegment<byte> data, bool reliable) { }
            public void Dispose() => Disconnect();
            public void Deliver(IMessage message, PacketType type)
                => OnData?.Invoke(new ArraySegment<byte>(PacketCodec.Encode(type, message)), true);
        }

        private sealed class Events : IMatchEventBus
        {
            private readonly EventBus _inner = new EventBus();
            public int DisposeCalls;
            public Exception Failure;
            public bool IsDisposed => _inner.IsDisposed;
            public int MaxQueued => _inner.MaxQueued;
            public bool StrictMode { get => _inner.StrictMode; set => _inner.StrictMode = value; }
            public void Tick(float dt) => _inner.Tick(dt);
            public void Publish<T>(T value) where T : class => _inner.Publish(value);
            public IEventSubscription Subscribe<T>(Action<T> handler, int priority = 0) where T : class => _inner.Subscribe(handler, priority);
            public void PublishSignal<T>(in T value) where T : struct => _inner.PublishSignal(in value);
            public IEventSubscription SubscribeSignal<T>(SignalHandler<T> handler, int priority = 0) where T : struct => _inner.SubscribeSignal(handler, priority);
            public void PublishQueued<T>(T value, int delayFrames = 1) where T : class => _inner.PublishQueued(value, delayFrames);
            public void Dispose() { DisposeCalls++; _inner.Dispose(); ThrowCleanupFailure(Failure); }
        }

        private sealed class Diagnostics : IBattleDevDiagnostics
        {
            public BattleContext Current;
            public int AttachCalls, DetachCalls;
            public Exception AttachFailure, DetachFailure;
            public void Attach(BattleContext context) { AttachCalls++; Current = context; if (AttachFailure != null) throw AttachFailure; }
            public void Detach(BattleContext context)
            {
                DetachCalls++;
                if (ReferenceEquals(Current, context)) Current = null;
                ThrowCleanupFailure(DetachFailure);
            }
        }

        private sealed class View : IBattleViewGroup
        {
            public int DisposeCalls;
            public Exception Failure;
            public UniTask LoadAsync(CancellationToken ct) => UniTask.CompletedTask;
            public void Tick(float dt) { }
            public void TickPreSample() { }
            public void Dispose() { DisposeCalls++; ThrowCleanupFailure(Failure); }
        }

        private sealed class Fixture : IDisposable, IMatchRuntime, IBattleDomainFactory
        {
            public ClientScope Scope { get; } = new ClientScope("B6k-Test-Match");
            public Transport Wire { get; } = new Transport();
            public BattleClient Battle { get; }
            public IBattleClient Client => Battle;
            public MatchTestRules Rules { get; }
            public Func<int, SimMapData> Maps => _ => Map();
            public Func<int, int> ResolveMapId => id => id;
            public Events Bus { get; } = new Events();
            public BattleContext Context { get; }
            public BattleDomain Domain { get; }
            public Fixture(bool seed = true)
            {
                Rules = seed ? new MatchTestRules() : null;
                Battle = new BattleClient("127.0.0.1", 17777, "B6k-Lifetime", "test", LiteProtocol.BuildHash.Value, Wire);
                Context = new BattleContext(Battle, Scope, new BattleLogContext(), map: Map(), rules: Rules);
                Domain = new BattleDomain(Context, Bus);
            }
            public BattleDomain Create(IMatchRuntime account, MatchTestRules rules = null) => Domain;
            public void StartWithRules()
            {
                Wire.Deliver(new JoinAck { PlayerId = 0 }, PacketType.JoinAck);
                Wire.Deliver(new StartGame { Seed = 1, ConfigHash = CombatConfigDigest.WithTestRules(0u, true, false), Match = new MatchStateDelta { GmFlags = MatchTestRules.FlagNoDeath } }, PacketType.StartGame);
            }
            public void Dispose() { Bus.Failure = null; Domain.Dispose(); Battle.Dispose(); Scope.Dispose(); }
        }

        private static SimMapData Map()
            => SimMapBuilder.Build(0f, 100f, 100f, Array.Empty<SimObstacle>(), 0,
                new[] { new SimVector3(0f, 0f, 0f), new SimVector3(10f, 0f, 0f) }, 2);

        private bool _wasPublished;
        private CombatValues _previousValues;
        [SetUp]
        public void PublishValues()
        {
            _wasPublished = CombatConfig.TryGetLoaded(out _previousValues);
            CombatConfig.Publish(CombatValues.Default);
        }
        [TearDown]
        public void RestoreValues() { if (_wasPublished) CombatConfig.Publish(_previousValues); }

        [Test]
        public void DirectConstructionDevAttachFailureRollsBackBindingsButNotOwnedMatch()
        {
            using var f = new Fixture();
            var dev = new DevPort { AttachFailure = new InvalidOperationException("dev attach") };
            var diagnostics = new Diagnostics();
            Assert.AreSame(dev.AttachFailure, Assert.Throws<InvalidOperationException>(() => new BattleSession(f.Domain, dev, diagnostics)));
            Assert.IsNull(dev.MatchRules);
            Assert.AreEqual(1, dev.DetachCalls);
            Assert.AreEqual(0, diagnostics.AttachCalls);
            Assert.AreEqual(0, f.Bus.DisposeCalls, "直接构造者仍拥有 Match");
            dev.AttachFailure = null;
            Assert.DoesNotThrow(f.StartWithRules, "失败会话已撤 RulesBound 回调");
            Assert.AreEqual(1, dev.AttachCalls);
        }

        [Test]
        public void DiagnosticsPartialAttachFailureDetachesBothAndPreservesCleanupFailures()
        {
            using var f = new Fixture();
            var original = new InvalidOperationException("diagnostics attach");
            var dev = new DevPort { DetachFailure = new ApplicationException("dev detach") };
            var diagnostics = new Diagnostics { AttachFailure = original, DetachFailure = new ApplicationException("diagnostics detach") };
            Assert.AreSame(original, Assert.Throws<InvalidOperationException>(() => new BattleSession(f.Domain, dev, diagnostics)));
            Assert.IsNull(dev.MatchRules);
            Assert.IsNull(diagnostics.Current);
            Assert.AreSame(dev.DetachFailure, original.Data[nameof(IDevSession)]);
            Assert.AreSame(diagnostics.DetachFailure, original.Data[nameof(IBattleDevDiagnostics)]);
            Assert.AreEqual(1, diagnostics.DetachCalls);
            Assert.AreEqual(0, f.Bus.DisposeCalls);
        }

        [Test]
        public void RulesBoundFailureBeforeContextWritebackDetachesAttemptedRules()
        {
            using var f = new Fixture(false);
            var dev = new DevPort { AttachFailure = new InvalidOperationException("late attach") };
            var run = new BattleSession(f.Domain, dev);
            Assert.AreSame(dev.AttachFailure, Assert.Throws<InvalidOperationException>(f.StartWithRules));
            Assert.IsNull(f.Context.MatchRules, "事件回调抛错发生在 Context 写回之前");
            Assert.IsNotNull(dev.MatchRules, "外部 Attach 已产生副作用");
            run.Dispose();
            Assert.IsNull(dev.MatchRules);
            Assert.AreEqual(1, dev.DetachCalls);
            Assert.AreEqual(1, f.Bus.DisposeCalls);
        }

        [TestCase(1)]
        [TestCase(2)]
        [TestCase(4)]
        [TestCase(8)]
        [TestCase(15)]
        public void DisposeAttemptsEveryResourceOnceAndPreservesFirstException(int failing)
        {
            using var f = new Fixture();
            var errors = new[] { new ApplicationException("dev"), new ApplicationException("diagnostics"), new ApplicationException("view"), new ApplicationException("match") };
            var dev = new DevPort { DetachFailure = (failing & 1) != 0 ? errors[0] : null };
            var diagnostics = new Diagnostics { DetachFailure = (failing & 2) != 0 ? errors[1] : null };
            var view = new View { Failure = (failing & 4) != 0 ? errors[2] : null };
            f.Bus.Failure = (failing & 8) != 0 ? errors[3] : null;
            var run = new BattleSession(f.Domain, dev, diagnostics);
            run.AttachView(view);
            Exception first = null;
            for (int i = 0; i < errors.Length; i++) if ((failing & (1 << i)) != 0) { first = errors[i]; break; }
            var actual = Assert.Throws<ApplicationException>(run.Dispose);
            Assert.AreSame(first, actual);
            Assert.That(actual.StackTrace, Does.Contain(nameof(ThrowCleanupFailure)), "原始端口抛错帧经 EDI 保留");
            Assert.IsNull(run.View);
            Assert.IsNull(dev.MatchRules);
            Assert.IsNull(diagnostics.Current);
            Assert.AreEqual(1, dev.DetachCalls);
            Assert.AreEqual(1, diagnostics.DetachCalls);
            Assert.AreEqual(1, view.DisposeCalls);
            Assert.AreEqual(1, f.Bus.DisposeCalls);
            if (failing == 15)
            {
                Assert.AreSame(errors[1], actual.Data[nameof(IBattleDevDiagnostics)]);
                Assert.AreSame(errors[2], actual.Data[nameof(BattleSession.View)]);
                Assert.AreSame(errors[3], actual.Data[nameof(BattleSession.Match)]);
            }
            Assert.DoesNotThrow(run.Dispose);
            Assert.AreEqual(1, f.Bus.DisposeCalls);
            Assert.AreEqual(1, dev.DetachCalls);
            Assert.AreEqual(1, diagnostics.DetachCalls);
            Assert.AreEqual(1, view.DisposeCalls);
        }

        [Test]
        public void FactoryFailureReleasesMatchExactlyOnceWithoutReplacingOriginalException()
        {
            using var f = new Fixture();
            var dev = new DevPort { AttachFailure = new InvalidOperationException("construct") };
            f.Bus.Failure = new ApplicationException("match cleanup");
            var factory = new BattleRunFactory(f, dev);
            var actual = Assert.Throws<InvalidOperationException>(() => factory.Create(f));
            Assert.AreSame(dev.AttachFailure, actual);
            Assert.AreSame(f.Bus.Failure, actual.Data[nameof(BattleDomain)]);
            Assert.AreEqual(1, f.Bus.DisposeCalls);
            Assert.IsNull(dev.MatchRules);
            f.Domain.Dispose();
            Assert.AreEqual(1, f.Bus.DisposeCalls);
        }

        [Test]
        public void OldSessionCannotDetachNewSessionRealDevBindings()
        {
            using var old = new Fixture();
            using var next = new Fixture();
            var dev = new DevSession();
            var diagnostics = new DevBattleDiagnostics();
            BattleContext previous = BattleDiagnostics.Current;
            var first = new BattleSession(old.Domain, dev, diagnostics);
            var second = new BattleSession(next.Domain, dev, diagnostics);
            try
            {
                first.Dispose();
                Assert.AreSame(next.Rules, dev.MatchRules);
                Assert.AreSame(next.Context, BattleDiagnostics.Current);
                second.Dispose();
                Assert.IsNull(dev.MatchRules);
                Assert.IsNull(BattleDiagnostics.Current);
            }
            finally { first.Dispose(); second.Dispose(); BattleDiagnostics.Attach(previous); }
        }

        private sealed class DevPort : IDevSession
        {
            public int AttachCalls, DetachCalls;
            public Exception AttachFailure, DetachFailure;
            public MatchTestRules MatchRules { get; private set; }
            public void AttachMatchRules(MatchTestRules rules) { AttachCalls++; MatchRules = rules; if (AttachFailure != null) throw AttachFailure; }
            public void DetachMatchRules(MatchTestRules rules) { DetachCalls++; if (ReferenceEquals(MatchRules, rules)) MatchRules = null; ThrowCleanupFailure(DetachFailure); }
            public bool Active => false;
            public bool IsDevelopmentBuild => true;
            public bool DirectToTrainingEnabled => false;
            public bool NoDeath => false;
            public bool InfiniteAmmo => false;
            public bool LaserSight => false;
            public bool DamageNumbers => false;
            public bool AutoHeadshot => false;
            public bool TeleportEnabled => false;
            public bool BotFrozen => false;
            public bool BotInfiniteHp => false;
            public int BotCount => 0;
            public float HeadHitLineOverride => -1f;
            public float HeadshotRadiusOverride => -1f;
            public int WeaponDamageOverride => -1;
            public int WeaponRpmOverride => -1;
            public bool DrawHeadshotDebug => false;
            public ILocalTestHooks LocalTest => null;
            public void SetActive(bool active) { }
            public void ApplyEnterDefaults() { }
            public void RequestEnter() { }
            public void RequestExit() { }
            public void RequestTeleport() { }
            public bool TakeEnterRequest(out LocalBattleRequest request)
            {
                request = default;
                return false;
            }
            public bool TakeExitRequest() => false;
            public bool TakeTeleportRequest() => false;
        }
    }
}
