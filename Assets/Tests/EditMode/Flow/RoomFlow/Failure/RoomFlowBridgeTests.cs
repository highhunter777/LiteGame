using LiteGame.Battle.Session.Online.Logic.Network.Session;
using LiteGame.Battle.Session.Online.Logic.Room;
using System;
using System.Threading.Tasks;
using Cysharp.Threading.Tasks;
using LiteFramework.Core.Event;
using LiteGame.App.Contracts.BattleLifecycle;
using LiteProtocol.Proto;
using NUnit.Framework;

using ProtoOwnerChanged = LiteProtocol.Proto.OwnerChanged;
namespace LiteGame.Tests.EditMode
{
    /// <summary>RoomBridge 会话装订：旧会话解绑后零回放、重复 Bind 先摘旧，投影只归当前会话。</summary>
    public sealed class RoomFlowBridgeTests
    {
        [Test]
        public async Task 旧会话解绑后事件不回到新投影()
        {
            using var events = new EventBus();
            var bridge = new RoomBridge(events);
            var old = new FakeRoomSession { IsOwner = true, ExpectedPlayers = 2, Seats = Seats("Old") };
            var fresh = new FakeRoomSession { IsOwner = false, ExpectedPlayers = 4, Seats = Seats("New") };
            int changes = 0;
            events.Subscribe<RoomWaitingChangedEvent>(_ => changes++);

            bridge.BindSession(old);
            events.DrainDomainEvents();
            RoomWaitingSnapshot first = bridge.Snapshot;
            Assert.IsTrue(first.IsOwner, "装订后可立即读取房主事实");
            Assert.AreEqual(2, first.ExpectedPlayers);
            Assert.AreEqual("Old", first.Seats[0].Name);
            var leaving = bridge.StartMatchAsync();
            Action late = old.CaptureLateCallbacks();
            bridge.UnbindSession();
            events.DrainDomainEvents();
            Assert.IsNull(bridge.Snapshot, "离场清空候战投影");
            Assert.AreEqual(StartMatchStatus.SessionEnded, (await leaving).Status);
            int afterLeaving = changes;
            late();
            events.DrainDomainEvents();
            Assert.AreEqual(afterLeaving, changes);
            Assert.IsNull(bridge.Snapshot, "离场后旧回调不得恢复投影");

            bridge.BindSession(fresh);
            events.DrainDomainEvents();
            RoomWaitingSnapshot current = bridge.Snapshot;
            Assert.IsFalse(current.IsOwner, "投影来自新会话");
            Assert.AreEqual(4, current.ExpectedPlayers);
            Assert.AreEqual("New", current.Seats[0].Name);
            int baseline = changes;

            old.RaiseOwnerChanged();
            old.RaiseSeats(Seats("Old-Late"));
            late();
            events.DrainDomainEvents();

            Assert.AreEqual(baseline, changes, "旧会话事件不得再次发布投影");
            Assert.AreSame(current, bridge.Snapshot, "旧事件不得改写新投影");
            Assert.AreEqual("Old", first.Seats[0].Name, "已读取的快照不随协议缓存变化");
        }

        [Test]
        public async Task 重复Bind先摘旧_开局请求只归新会话()
        {
            using var events = new EventBus();
            var bridge = new RoomBridge(events);
            var old = new FakeRoomSession { IsOwner = true, Seats = Seats("Old") };
            var fresh = new FakeRoomSession { IsOwner = false, Seats = Seats("New") };
            int changes = 0;
            events.Subscribe<RoomWaitingChangedEvent>(_ => changes++);

            bridge.BindSession(old);
            Action late = old.CaptureLateCallbacks();
            var previous = bridge.StartMatchAsync();
            bridge.BindSession(fresh);
            events.DrainDomainEvents();
            Assert.AreEqual(StartMatchStatus.SessionEnded, (await previous).Status);
            int baseline = changes;
            var opening = bridge.StartMatchAsync();
            Assert.AreEqual(1, fresh.StartRequests, "开局请求只发到当前会话");
            Assert.AreEqual(1, old.StartRequests);
            Assert.AreEqual(StartMatchStatus.Busy, (await bridge.StartMatchAsync()).Status);
            Assert.AreEqual(1, fresh.StartRequests, "已有在途请求时不得重发");

            old.RaiseOwnerChanged();
            old.RaiseSeats(Seats("Old-Late"));
            old.RaiseStartDenied("old-denied");
            late();
            events.DrainDomainEvents();

            Assert.AreEqual(baseline, changes, "重复 Bind 后旧会话事件不得回放");
            Assert.AreEqual(UniTaskStatus.Pending, opening.Status, "旧裁决不得完成新请求");
            Assert.AreEqual("New", bridge.Snapshot.Seats[0].Name);

            fresh.IsOwner = true;
            fresh.RaiseOwnerChanged();
            Assert.IsTrue(bridge.Snapshot.IsOwner, "当前会话房主迁移正常投影");
            fresh.RaiseSeats(Seats("New-2"));
            fresh.RaiseStartDenied("fresh-denied");
            events.DrainDomainEvents();
            Assert.AreEqual(baseline + 2, changes, "当前会话房主和席位变化各发布一次");
            Assert.AreEqual("New-2", bridge.Snapshot.Seats[0].Name);
            StartMatchResult rejected = await opening;
            Assert.AreEqual(StartMatchStatus.Rejected, rejected.Status);
            Assert.AreEqual("fresh-denied", rejected.Reason);

            var retry = bridge.StartMatchAsync();
            Assert.AreEqual(2, fresh.StartRequests);
            fresh.RaiseStarted();
            events.DrainDomainEvents();
            Assert.AreEqual(StartMatchStatus.Started, (await retry).Status);
            Assert.IsNull(bridge.Snapshot, "权威开局后清空候战投影");
        }

        private static RoomSeats Seats(string name)
        {
            var seats = new RoomSeats();
            seats.Seats.Add(new SeatInfo { PlayerId = 1, DisplayName = name, Connected = true });
            return seats;
        }

        private sealed class FakeRoomSession : IRoomSessionFace
        {
            public bool IsOwner { get; set; }
            public int ExpectedPlayers { get; set; }
            public RoomSeats Seats { get; set; }
            public bool HasStarted { get; private set; }
            public bool HasEnded => false;
            public ClientSessionPhase Phase => ClientSessionPhase.Connected;
            public int StartRequests;

            public event Action<ProtoOwnerChanged> OwnerChanged;
            public event Action<RoomSeats> RoomSeatsChanged;
            public event Action<StartMatchResponse> StartMatchDenied;
            public event Action<StartGame> StartGameReceived;
            public event Action<MatchEnded> MatchEndedReceived { add { } remove { } }
            public event Action<ClientSessionPhase, ClientSessionPhase> PhaseChanged { add { } remove { } }

            public bool TrySendStartMatchRequest()
            {
                StartRequests++;
                return true;
            }

            public void RaiseOwnerChanged() => OwnerChanged?.Invoke(new ProtoOwnerChanged { PlayerId = 1 });
            public void RaiseSeats(RoomSeats seats)
            {
                Seats = seats;
                RoomSeatsChanged?.Invoke(seats);
            }

            public void RaiseStartDenied(string reason)
                => StartMatchDenied?.Invoke(new StartMatchResponse { Reason = reason });

            public void RaiseStarted()
            {
                HasStarted = true;
                StartGameReceived?.Invoke(new StartGame());
            }

            public Action CaptureLateCallbacks()
            {
                var owner = OwnerChanged;
                var seats = RoomSeatsChanged;
                var denied = StartMatchDenied;
                var started = StartGameReceived;
                return () =>
                {
                    owner?.Invoke(new ProtoOwnerChanged { PlayerId = 1 });
                    seats?.Invoke(RoomFlowBridgeTests.Seats("Old-Captured"));
                    denied?.Invoke(new StartMatchResponse { Reason = "old-captured" });
                    started?.Invoke(new StartGame());
                };
            }
        }
    }
}
