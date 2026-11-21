using System.Collections.Generic;
using System.Linq;
using LiteSim;
using LiteSim.Tests;
using Server.Features.Room.Kernel;
using Xunit;

namespace LiteNet.Tests
{
    public sealed class OwnerStartEarlyTests
    {
        private static List<RoomOutput> Run(RoomRuntime room, in RoomCommand cmd)
        {
            var outputs = new List<RoomOutput>();
            room.Execute(cmd, outputs);
            return outputs;
        }

        private static MatchPhase Phase(RoomRuntime room)
        {
            var outputs = new List<RoomOutput>();
            room.Execute(RoomCommand.Tick(0), outputs);                  // 推一帧不改变相位，读 Phase（属性直读即可）
            return room.Phase;
        }

        [Fact]
        public void 旧房主重连不夺回_非owner离席不触发迁移()
        {
            var room = new RoomRuntime(new RoomConfig { Map = TestMaps.Greybox(), RoomId = "R", ExpectedPlayers = 4, Seed = 7 });
            Run(room, RoomCommand.Join(101));                              // p0 = owner
            Run(room, RoomCommand.Join(202));
            Run(room, RoomCommand.Join(303));                              // 驻留席位：房主离席后房间不因全员离场收尾

            var nonOwner = Run(room, RoomCommand.Disconnect(202));          // 非 owner 离席：无迁移广播（席位释放）
            Assert.Empty(nonOwner.OfType<SignalOutput>().Where(s => s.Signal is OwnerChanged));

            var ownerLeft = Run(room, RoomCommand.Disconnect(101));         // 房主离席 → 席位释放 + owner 迁移
            var changed = ownerLeft.OfType<SignalOutput>().Select(s => s.Signal).OfType<OwnerChanged>().Single();
            Assert.Equal(2, changed.PlayerId);                              // p1 已释放（未开局离场即让位）——owner 转在线的 p2

            // 旧房主重新进房：空位复用拿回 0 号位——但**不凭号位二次称主**（owner 位已在 p2）
            var rejoined = Run(room, RoomCommand.Join(909));
            var pa = rejoined.OfType<SignalOutput>().Select(s => s.Signal).OfType<PlayerAdmitted>().Single();
            Assert.Equal(0, pa.PlayerId);                                   // 最低空位复用（释放的 0 号位）
            Assert.False(pa.IsOwner);

            var retry = Run(room, RoomCommand.StartEarly(0));               // 旧房主夺不回：被拒
            Assert.Contains(retry, o => o is StartRejectedOutput);
            Assert.Equal(MatchPhase.WaitingForPlayers, Phase(room));

            var newOwner = Run(room, RoomCommand.StartEarly(2));            // 房主位在 p2
            Assert.Contains(newOwner, o => o is SignalOutput s && s.Signal is MatchStarted);
        }

        [Fact]
        public void 独房主离席保持owner_对局中全断线仍转最低保留席位()
        {
            var solo = new RoomRuntime(new RoomConfig { Map = TestMaps.Greybox(), RoomId = "S", ExpectedPlayers = 2, Seed = 7 });
            Run(solo, RoomCommand.Join(101));
            var out1 = Run(solo, RoomCommand.Disconnect(101));               // 只剩房主一人：保持原位（无人可转）
            Assert.Empty(out1.OfType<SignalOutput>().Where(s => s.Signal is OwnerChanged));
            Assert.Equal(MatchPhase.Aborted, Phase(solo));                   // 且全员离场 → 未开局房收尾（不留永驻空房）

            // 未开局离场即释放（空位复用）——"全断线也转"只在对局中有意义（断线席位**保留**可重连，
            // 重连者接管 owner 防"回来的人都不是房主"死局）；未开局路径下离场者已让位、无主可迁。
            var multi = new RoomRuntime(new RoomConfig { Map = TestMaps.Greybox(), RoomId = "M", ExpectedPlayers = 4, Seed = 7 });
            Run(multi, RoomCommand.Join(101));                               // p0=owner
            Run(multi, RoomCommand.Join(202));
            Run(multi, RoomCommand.StartEarly(0));                           // 开局：此后离场席位保留（重连窗口）
            Run(multi, RoomCommand.Disconnect(202));                         // p1 对局中断线（席位保留）
            var out2 = Run(multi, RoomCommand.Disconnect(101));              // 房主再断（其余席位全为保留的断线席位）
            var changed = out2.OfType<SignalOutput>().Select(s => s.Signal).OfType<OwnerChanged>().Single();
            Assert.Equal(1, changed.PlayerId);                              // 仍转给最低其余席位（迁移先于收尾）
            Assert.Equal(MatchPhase.Closed, Phase(multi));                   // 随后全员离场 → 结算收尾
        }

        [Fact]
        public void 对局中房主离席_owner优先转在线席位_断线保留席位不优先()
        {
            // 对局中断线席位**保留**（重连窗口内可重绑）——owner 位若转给断线席位，重连后归属混乱；
            // 在线席位（Active/Restoring）优先。未开局路径无此形态（离场即释放、无断线保留席位）。
            var room = new RoomRuntime(new RoomConfig { Map = TestMaps.Greybox(), RoomId = "R", ExpectedPlayers = 3, Seed = 7 });
            Run(room, RoomCommand.Join(101));                              // p0 = owner
            Run(room, RoomCommand.Join(202));                              // p1
            Run(room, RoomCommand.Join(303));                              // p2
            Run(room, RoomCommand.StartEarly(0));                          // 开局

            Run(room, RoomCommand.Disconnect(202));                        // p1 对局中断线（席位保留，可重连）

            var outputs = Run(room, RoomCommand.Disconnect(101));          // 房主断线 → owner 位迁移
            var changed = outputs.OfType<SignalOutput>().Select(s => s.Signal).OfType<OwnerChanged>().Single();
            Assert.Equal(2, changed.PlayerId);                             // 转给在线 p2，不是最低号但断线保留的 p1
            Assert.Equal(MatchPhase.Running, Phase(room));                  // 对局继续（p2 在座不收尾）
        }

    }
}
