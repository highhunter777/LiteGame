using System;
using LiteCodec.Snapshot;
using LiteGame.Battle.Session.Online.Logic.Network.Session;
using LiteNet.Transport;
using LiteSim.World;
using Xunit;

namespace LiteNet.Tests
{
    /// <summary>客户端快照帧号单调守卫：UDP 乱序旧包与同帧重复包不得回退 LastSnapshotFrame。</summary>
    public sealed class RoomClientSnapshotOrderTests
    {
        private sealed class FakeTransport : IClientTransport
        {
            public bool Connected => true;
            public event Action OnConnected;
            public event Action<ArraySegment<byte>, bool> OnData;
            public event Action OnDisconnected;
            public void Connect(string address, int port) => OnConnected?.Invoke();
            public void Disconnect() => OnDisconnected?.Invoke();
            public void TickIncoming() { }
            public void TickOutgoing() { }
            public void Send(ArraySegment<byte> data, bool reliable) { }
            public void Raise(byte[] packet) => OnData?.Invoke(new ArraySegment<byte>(packet), false);
            public void Dispose() { }
        }

        private static byte[] Snapshot(int frame)
            => BinarySnapshotEncoder.EncodeFullCopy(frame, new WorldState { Frame = frame }, 0, 0L);

        [Fact]
        public void 旧快照与同帧重复包_不覆盖已应用帧()
        {
            var transport = new FakeTransport();
            using var client = new RoomClient(transport);
            int delivered = 0;
            client.OnSnapshot += _ => delivered++;

            transport.Raise(Snapshot(5));
            transport.Raise(Snapshot(4));
            transport.Raise(Snapshot(5));

            Assert.Equal(1, delivered);
            Assert.Equal(5, client.LastSnapshotFrame);
        }
    }
}
