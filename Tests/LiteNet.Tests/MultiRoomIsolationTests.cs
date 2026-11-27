using LiteCodec;
using System;
using LiteTesting;
using LiteProtocol;
using LiteProtocol.Proto;
using Server.Features.Room.Kernel;
using Xunit;
using LiteSim.Tests;
using Server.Features.Room.Hosting;
using Server.Apps.GameRoom;
using Server.Apps.GameRoom.Monitor;
using Server.Apps.GameRoom.Rooms;
namespace LiteNet.Tests
{
    /// <summary>
    /// 多房间隔离与动态建房（《框架先行》§6 样例④"**使用至少两个独立房间验证隔离**"、 §8 准入项「联机宿主闭环」"…**两房间隔离**…通过"。）。
    /// </summary>
    [Trait(TestTrait.Category, TestCategory.Integration)]
    public sealed class MultiRoomIsolationTests
    {
        private const string Config = @"{
            ""port"": 45001, ""max_rooms"": 2, ""audience"": """",
            ""default_template"": ""two"",
            ""rooms"": { ""two"": { ""expected_players"": 2 }, ""four"": { ""expected_players"": 4 } }
        }";

        private static (GameRoomHost host, FakeRoomTransport t, GameRoomConfig cfg) NewHost(int maxRooms = 2)
        {
            var cfg = GameRoomConfig.Parse(Config.Replace(@"""max_rooms"": 2", $@"""max_rooms"": {maxRooms}"));
            var t = new FakeRoomTransport();
            // 配置驱动形态：**不预置房间**——所有房间首次进房时按模板创建，容量上限就是全部房间数。
            var host = new GameRoomHost(t, new GameRoomHostOptions { GameRoomConfig = cfg, Map = TestMaps.Greybox() });
            return (host, t, cfg);
        }

        private static byte[] JoinPacket(string roomId)
        {
            return PacketCodec.Encode(PacketType.Join, new JoinRequest
            {
                RoomId = roomId,
                Token = "tok",
                BuildHash = GameRoomHost.ServerBuildHash,
            });
        }

        [Fact]
        public void 两个roomId_建成两个独立房间_席位互不可见()
        {
            var h = NewHost();
            using var host = h.host;

            h.t.RaiseConnected(1);
            h.t.RaiseData(1, JoinPacket("Room-A"));
            h.t.RaiseConnected(2);
            h.t.RaiseData(2, JoinPacket("Room-B"));

            Assert.True(host.TryGetRoom("Room-A", out RoomRuntime roomA));
            Assert.True(host.TryGetRoom("Room-B", out RoomRuntime roomB));
            Assert.NotSame(roomA, roomB);                      // §116：一个 roomId 一个独立 RoomActor

            Assert.Equal(1, roomA.NextPlayerId);               // 各自只有一人
            Assert.Equal(1, roomB.NextPlayerId);
            Assert.Single(roomA.MemberIds());
            Assert.Single(roomB.MemberIds());

            // 席位是**各自从 0 起**的编号空间——不是全局序号
            Assert.Equal(0, roomA.MemberIds()[0]);
            Assert.Equal(0, roomB.MemberIds()[0]);
        }

        [Fact]
        public void 达房间容量上限_拒绝新建房且不影响既有房间()
        {
            var h = NewHost(maxRooms: 2);                 // 容量 2 格，无预置房
            using var host = h.host;

            h.t.RaiseConnected(1);
            h.t.RaiseData(1, JoinPacket("Room-A"));       // 第 1 格，应成功
            Assert.NotNull(h.t.LastJoinAck(1));

            h.t.RaiseConnected(2);
            h.t.RaiseData(2, JoinPacket("Room-B"));       // 第 2 格，应成功
            Assert.NotNull(h.t.LastJoinAck(2));
            Assert.Equal(2, host.RoomCount);

            h.t.RaiseConnected(3);
            h.t.RaiseData(3, JoinPacket("Room-C"));       // 第 3 格 → 超容量
            Assert.Null(h.t.LastJoinAck(3));              // 拒绝进房（不静默排队）
            Assert.Equal(2, host.RoomCount);              // 房间表未增长
            Assert.Equal(1, host.Ops.RoomsRejectedAtCapacity);

            // 既有房间不受影响
            Assert.True(host.TryGetRoom("Room-A", out _));
            Assert.True(host.TryGetRoom("Room-B", out _));
        }

        [Fact]
        public void 票据先于建房_垃圾票据打不同房号不会撑大房间表()
        {
            // 顺序纪律：若先建房再验票，任何人拿垃圾 token 遍历 roomId 就能把房间表撑到容量上限。
            var issuer = TestTicketIssuer.Random("k1");
            var cfg = GameRoomConfig.Parse(Config);
            var t = new FakeRoomTransport();
            using var host = new GameRoomHost(t, new GameRoomHostOptions { TicketValidator = new HmacJoinTicketValidator(new[] { issuer.AsValidatorKey() }), Audience = "", GameRoomConfig = cfg, Map = TestMaps.Greybox() });

            for (int i = 0; i < 20; i++)
            {
                t.RaiseConnected(100 + i);
                t.RaiseData(100 + i, JoinPacket("Junk-" + i));
            }

            Assert.Equal(0, host.RoomCount);                        // 一个房间都没建
            Assert.Equal(0, host.Ops.RoomsRejectedAtCapacity);      // 走的不是容量拒绝，是票据拒绝
            Assert.True(host.TicketRejections(JoinTicketRejection.Malformed) >= 20);
        }

    }
}
