using LiteSim.Input;
using System.Collections.Generic;
using LiteSim;
using LiteSim.Tests;
using Server.Features.Room.Kernel;
using Xunit;
using Server.Features.Room.Hosting;


namespace LiteNet.Tests
{
    public sealed class RoomInputTests
    {
        private const long SharedSeed = 20260919L;

        [Fact]
        public void 同tick两名玩家开火_两人都记回溯判定()
        {
            (RoomRuntime room, Session s1, Session s2) = BuildStartedRoom();
            int frame = room.AuthSim.Frame + 1;                   // inputDelay=1：客户端发"下一帧"

            Input(room, s1, FirePacket(frame, ackSnapshot: room.AuthSim.Frame));
            Input(room, s2, FirePacket(frame, ackSnapshot: room.AuthSim.Frame));

            Step(room);

            // 修正前：pending 是单槽 → 只有后到的那名玩家被记回溯（先到的静默丢失）
            Assert.Equal(2, room.FireInputsProcessed);
        }

        [Fact]
        public void 同一玩家同tick多次开火_只记一次回溯()
        {
            (RoomRuntime room, Session s1, _) = BuildStartedRoom();
            int frame = room.AuthSim.Frame + 1;

            Input(room, s1, FirePacket(frame, room.AuthSim.Frame));
            Input(room, s1, FirePacket(frame, room.AuthSim.Frame));   // 冗余重发（同帧）

            Step(room);
            Assert.Equal(1, room.FireInputsProcessed);            // 同帧去重 + 每玩家一次
        }

        // ---- 命令面装配（App 层映射的测试等价物）----

        private static (RoomRuntime room, Session s1, Session s2) BuildStartedRoom()
        {
            var room = new RoomRuntime(new RoomConfig { Map = TestMaps.Greybox(), RoomId = "InputTest", Seed = SharedSeed });
            var seats = new Session[room.ExpectedPlayers];

            var s1 = new Session(1, 0);
            var s2 = new Session(2, 0);
            Join(room, s1, seats);
            Join(room, s2, seats);
            room.Execute(RoomCommand.StartEarly(0), new List<RoomOutput>());   // 房主开局（满员不再自动开局）
            Assert.True(room.Started);
            return (room, s1, s2);
        }

        private static void Join(RoomRuntime room, Session session, Session[] seats)
        {
            var outputs = new List<RoomOutput>();
            room.Execute(RoomCommand.Join(session.ConnectionId), outputs);
            foreach (RoomOutput o in outputs)
            {
                if (o is SignalOutput { Signal: PlayerAdmitted pa })
                {
                    session.PlayerId = pa.PlayerId;
                    seats[pa.PlayerId] = session;
                }
            }
        }

        private static void Input(RoomRuntime room, Session session, in ClientInputBatch batch)
        {
            var outputs = new List<RoomOutput>();
            room.Execute(RoomCommand.ClientInput(session.PlayerId, batch), outputs);
        }

        private static void Step(RoomRuntime room)
        {
            var outputs = new List<RoomOutput>();
            room.Execute(RoomCommand.Tick(0), outputs);
        }

        private static ClientInputBatch FirePacket(int frame, int ackSnapshot)
        {
            var frames = new SimInputFrame[ClientInputBatch.MaxFrames];
            frames[0] = new SimInputFrame { MoveX = 0f, MoveZ = 0f, AimPointX = 10f, AimPointY = 1f, AimPointZ = 0f, Buttons = SimInputFrame.ButtonFire };
            return new ClientInputBatch { Frame = frame, AckSnapshot = ackSnapshot, ViewFrame = 30, Count = 1, Frames = frames };
        }

    }
}
