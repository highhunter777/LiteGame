using LiteGame.Battle.Session.Entry.Logic;
using LiteGame.Battle.Session.Online.Logic.Network;
using LiteGame.Battle.Session.Entry;
using System;
using System.Collections.Generic;
using LiteFramework;
using LiteGame;
using LiteNet;
using LiteNet.Transport;
using Xunit;
using LiteGame.Battle.Session;
using LiteGame.Battle.Session.Online.Logic.Transport;
using LiteFramework.Core.Scope;
using LiteFramework.Hosting.Identity;
using Server.Features.Room.Hosting;
using Server.Apps.GameRoom.Rooms;
namespace LiteNet.Tests
{
    /// <summary>
    /// Match 会话工厂 L1 直测（《客户端依赖注入专项设计》§6/DI-3）： <see cref="MatchSessionFactory"/> 与 <see cref="BattleClient"/> 以**。
    /// </summary>
    public sealed class MatchSessionFactoryTests
    {
        private const string Host = "127.0.0.1";
        private const int Port = 17777;
        private const string RoomId = "Room-A";
        private const string Token = "c2-dev-token";

        /// <summary>假传输（全替身、零网络）：连接/断线手工驱动；Dispose 计数即"释放恰好一次"的观测点。</summary>
        private sealed class FakeClientTransport : IClientTransport
        {
            public bool Connected { get; private set; }
            public int ConnectCalls;
            public int DisposeCalls;
            public bool ThrowOnDispose;
            public event Action OnConnected;
            public event Action<ArraySegment<byte>, bool> OnData;
            public event Action OnDisconnected;

            public void Connect(string address, int port)
            {
                ConnectCalls++;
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

            public void Dispose()
            {
                DisposeCalls++;
                Disconnect();
                if (ThrowOnDispose) throw new InvalidOperationException("dispose failed");
            }
        }

        /// <summary>由真实根作用域持有，观测子会话不释放根资源。</summary>
        private sealed class RootMarker : IDisposable
        {
            public int DisposeCalls { get; private set; }
            public void Dispose() => DisposeCalls++;
        }

        private static ClientScope NewRoot(out RootMarker marker)
        {
            var root = new ClientScope("Root");
            marker = root.Register(new RootMarker());
            return root;
        }

        private static MatchSessionFactory NewFactory(ClientScope rootScope,
            Func<bool, MatchTransport> transportFactory = null)
            => new MatchSessionFactory(rootScope,
                transportFactory ?? (_ => new MatchTransport(new FakeClientTransport(), null)),
                new HandshakeIdentity(LiteProtocol.BuildHash.Value),
                new BattleClientFactory(),                 // 客户端只经端口工厂建（会话域不再 new 具体件）
                _ => null,                                 // 地图委托：本组用例只验会话装配/释放，不读判定图
                id => id);                                 // 行键裁决：本组用例不涉及地图行

        private sealed class ClientFactory : IBattleClientFactory
        {
            public Func<IClientTransport, IBattleClient> Build;
            public IBattleClient Create(string host, int port, string roomId, string token,
                string buildHash, IClientTransport transport) => Build(transport);
        }

        [Theory]
        [InlineData(false)]
        [InlineData(true)]
        public void 客户端构造失败_传输释放恰一次_清理异常不覆盖原异常(bool cleanupThrows)
        {
            using var root = new ClientScope("Root");
            var transport = new FakeClientTransport { ThrowOnDispose = cleanupThrows };
            var boom = new ArgumentException("client failed");
            var clients = new ClientFactory { Build = _ => throw boom };
            var factory = new MatchSessionFactory(root, _ => new MatchTransport(transport, null),
                new HandshakeIdentity(LiteProtocol.BuildHash.Value), clients, _ => null, id => id);
            Assert.Same(boom, Assert.Throws<ArgumentException>(() =>
                factory.Create(Host, Port, RoomId, Token, false)));
            Assert.Equal(1, transport.DisposeCalls);
            Assert.False(root.IsDisposed);
            if (cleanupThrows) Assert.IsType<InvalidOperationException>(boom.Data[nameof(IClientTransport)]);
        }

        [Fact]
        public void 客户端返回null_失败可见且回收传输()
        {
            using var root = new ClientScope("Root");
            var transport = new FakeClientTransport();
            var clients = new ClientFactory { Build = _ => null };
            var factory = new MatchSessionFactory(root, _ => new MatchTransport(transport, null),
                new HandshakeIdentity(LiteProtocol.BuildHash.Value), clients, _ => null, id => id);
            Assert.Throws<InvalidOperationException>(() => factory.Create(Host, Port, RoomId, Token, false));
            Assert.Equal(1, transport.DisposeCalls);
        }

        [Fact]
        public void 父域提供者失败_不启动传输构造()
        {
            using var root = new ClientScope("Root");
            int calls = 0;
            var boom = new InvalidOperationException("no account");
            var factory = new MatchSessionFactory(root,
                _ => { calls++; return new MatchTransport(new FakeClientTransport(), null); },
                new HandshakeIdentity(LiteProtocol.BuildHash.Value), new BattleClientFactory(), _ => null,
                id => id, () => throw boom);
            Assert.Same(boom, Assert.Throws<InvalidOperationException>(() =>
                factory.Create(Host, Port, RoomId, Token, false)));
            Assert.Equal(0, calls);
        }

        [Fact]
        public void 创建即入域_连接发Join_BattleClient解析同引用()
        {
            using ClientScope rootScope = NewRoot(out RootMarker marker);
            var transport = new FakeClientTransport();
            MatchSessionFactory factory = NewFactory(rootScope, _ => new MatchTransport(transport, null));

            MatchSession session = factory.Create(Host, Port, RoomId, Token, testRoom: false);

            Assert.Equal(1, transport.ConnectCalls);                    // 连接已发起（BattleClient 构造即 Connect）
            Assert.True(session.Battle.Connected);
            Assert.False(session.Scope.IsDisposed);
            Assert.False(rootScope.IsDisposed);
            Assert.Equal(0, marker.DisposeCalls);                              // 根域不随会话创建受染

            session.Dispose();
        }

        [Fact]
        public void 会话Dispose_传输与会话域恰好释放一次_幂等复释放()
        {
            using ClientScope rootScope = NewRoot(out RootMarker marker);
            var transport = new FakeClientTransport();
            MatchSessionFactory factory = NewFactory(rootScope, _ => new MatchTransport(transport, null));
            MatchSession session = factory.Create(Host, Port, RoomId, Token, testRoom: false);

            session.Dispose();
            session.Dispose();                                          // 幂等：第二次为 no-op

            Assert.Equal(1, transport.DisposeCalls);                    // 恰好一次（BattleClient.Dispose → 传输释放）
            Assert.True(session.Scope.IsDisposed);                       // 资源域随会话释放
            Assert.False(rootScope.IsDisposed);                          // 父作用域不随子释放
            Assert.Equal(0, marker.DisposeCalls);
        }

        [Fact]
        public void 工厂失败就地回滚_作用域与服务域无残留()
        {
            using ClientScope rootScope = NewRoot(out RootMarker marker);
            MatchSessionFactory factory = NewFactory(rootScope,
                _ => throw new InvalidOperationException("transport unavailable"));

            MatchSession session = null;
            try
            {
                session = factory.Create(Host, Port, RoomId, Token, testRoom: false);
                Assert.True(false, "传输工厂抛出时 Create 必须失败");
            }
            catch (InvalidOperationException)
            {
            }

            Assert.Null(session);                                       // 失败不交付半成品会话
            Assert.Equal(1, rootScope.OwnedCount);                      // 回滚干净：仅保留根域标记
            Assert.False(rootScope.IsDisposed);                          // 根域仍在（可重试进房）
            Assert.Equal(0, marker.DisposeCalls);
        }

        [Fact]
        public void 离场再进房_二次会话同构_旧实例已释放新实例独立()
        {
            using ClientScope rootScope = NewRoot(out RootMarker marker);
            var firstTransport = new FakeClientTransport();
            var secondTransport = new FakeClientTransport();
            IClientTransport current = firstTransport;
            MatchSessionFactory factory = NewFactory(rootScope, _ =>
            {
                IClientTransport t = current;
                current = secondTransport;
                return new MatchTransport(t, null);
            });

            MatchSession first = factory.Create(Host, Port, RoomId, Token, testRoom: false);
            IBattleClient firstBattle = first.Battle;
            ClientScope firstScope = first.Scope;
            first.Dispose();

            MatchSession second = factory.Create(Host, Port, RoomId, Token, testRoom: false);

            Assert.Equal(1, firstTransport.DisposeCalls);               // 旧局传输已释放（无旧局对象残留）
            Assert.NotSame(firstBattle, second.Battle);                  // 新会话新客户端
            Assert.Equal(1, secondTransport.ConnectCalls);               // 新传输连接恰一次
            Assert.True(second.Battle.Connected);
            Assert.True(firstScope.IsDisposed);                          // 旧作用域已死
            Assert.False(second.Scope.IsDisposed);
            Assert.False(rootScope.IsDisposed);                          // 根域跨会话存活
            Assert.Equal(0, marker.DisposeCalls);                  // 根域资源跨会话存活

            second.Dispose();
        }

        [Fact]
        public void 传输工厂被调用时收到测试房意图_产品装配根裁决()
        {
            using ClientScope rootScope = NewRoot(out RootMarker marker);
            var seen = new List<bool>();
            MatchSessionFactory factory = NewFactory(rootScope, testRoom =>
            {
                seen.Add(testRoom);
                return new MatchTransport(new FakeClientTransport(), null);
            });

            factory.Create(Host, Port, RoomId, Token, testRoom: false).Dispose();
            factory.Create(Host, Port, RoomId, Token, testRoom: true).Dispose();

            Assert.Equal(new[] { false, true }, seen);                   // 委托逐次透传——工厂不吞测试开关语义
        }
    }
}
