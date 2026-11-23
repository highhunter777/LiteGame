using LiteGame.Battle.Hud.Presentation;
using LiteGame.Battle.Hud.Presentation.Drivers;
using LiteGame.Battle.Hud;
using LiteSim.Match;
using LiteTesting;
using LiteTesting.Unity;
using NUnit.Framework;
using TMPro;
using UnityEngine;

namespace LiteGame.Tests.EditMode.Battle.Hud
{
    /// <summary>
    /// 局时倒计时驱动的 L2 EditMode 覆盖：显示状态机（未托管/不限时/进行/结束）+ 整秒脏位 + 上取整。
    /// </summary>
    public sealed class BattleMatchTimerEditModeTests : UnityTestBase
    {
        /// <summary>测试替身：只提供时钟事实（其余端口成员不被本驱动消费）。</summary>
        private sealed class ClockStub : IBattleReadModel
        {
            public BattleMatchClockFacts Clock;
            public bool HasClock = true;

            public int Frame => 0;
            public long LocalEntityId => 0L;
            public int PlayerCount => 0;
            public int TeamMode => 0;
            public int TeamScore => 0;

            public bool TryGetLocalPlayer(out BattleLocalPlayerFacts local) { local = default; return false; }
            public bool TryGetLocalRespawn(out BattleRespawnFacts respawn) { respawn = default; return false; }
            public bool TryGetMatchClock(out BattleMatchClockFacts clock)
            {
                clock = Clock;
                return HasClock;
            }
            public bool TryGetPlayerAt(int index, out BattlePlayerFacts player) { player = default; return false; }
            public string DisplayName(long entityId) => string.Empty;
        }

        private (RectTransform Root, TextMeshProUGUI Text) BuildTimer()
        {
            GameObject rootGo = Scope.CreateGameObject("Cot_MatchTimer", typeof(RectTransform));
            var root = (RectTransform)rootGo.transform;
            GameObject txtGo = Scope.CreateGameObject("Txt_MatchTimer", typeof(RectTransform));
            ((RectTransform)txtGo.transform).SetParent(root, false);
            var text = txtGo.AddComponent<TextMeshProUGUI>();
            return (root, text);
        }

        [Test]
        [Category(TestCategory.Contract)]
        public void 倒计时_进行中上取整显示mmss_整秒才写()
        {
            var (root, text) = BuildTimer();
            var stub = new ClockStub { Clock = new BattleMatchClockFacts(SimMatchPhase.Running, 10800) };
            var driver = new BattleMatchTimerDriver(stub, root, text);

            driver.Tick();
            Assert.IsTrue(root.gameObject.activeSelf, "进行中且 Timer>0 → 显示");
            Assert.AreEqual("03:00", text.text, "满局长显示 03:00（上取整，不是 02:59）");

            stub.Clock = new BattleMatchClockFacts(SimMatchPhase.Running, 10799);   // 同秒内
            driver.Tick();
            Assert.AreEqual("03:00", text.text, "同秒内不跳秒");

            stub.Clock = new BattleMatchClockFacts(SimMatchPhase.Running, 1);       // 剩最后一帧仍在 1 秒
            driver.Tick();
            Assert.AreEqual("00:01", text.text, "剩 1 帧显示 00:01");

            driver.Dispose();
            Assert.IsFalse(root.gameObject.activeSelf, "离场 → 收起");
            Assert.AreEqual(string.Empty, text.text, "离场 → 清文本");
        }

        [Test]
        [Category(TestCategory.Contract)]
        public void 倒计时_Timer归零且进行中_视为不限时隐藏()
        {
            var (root, text) = BuildTimer();
            var stub = new ClockStub { Clock = new BattleMatchClockFacts(SimMatchPhase.Running, 0) };
            var driver = new BattleMatchTimerDriver(stub, root, text);

            driver.Tick();
            Assert.IsFalse(root.gameObject.activeSelf, "Timer==0 且 Running → 不限时，隐藏");

            driver.Dispose();
        }

        [Test]
        [Category(TestCategory.Contract)]
        public void 倒计时_未托管隐藏_结束后保持0000()
        {
            var (root, text) = BuildTimer();
            var stub = new ClockStub { Clock = new BattleMatchClockFacts(SimMatchPhase.Unmanaged, 100) };
            var driver = new BattleMatchTimerDriver(stub, root, text);

            driver.Tick();
            Assert.IsFalse(root.gameObject.activeSelf, "未托管 → 隐藏");

            stub.Clock = new BattleMatchClockFacts(SimMatchPhase.Finished, 0);
            driver.Tick();
            Assert.IsTrue(root.gameObject.activeSelf, "已结束 → 显示（保持到离场）");
            Assert.AreEqual("00:00", text.text, "已结束冻结 00:00");

            driver.Dispose();
        }

        [Test]
        [Category(TestCategory.Contract)]
        public void 倒计时_无时钟事实时隐藏()
        {
            var (root, text) = BuildTimer();
            var stub = new ClockStub { HasClock = false };
            var driver = new BattleMatchTimerDriver(stub, root, text);

            driver.Tick();
            Assert.IsFalse(root.gameObject.activeSelf, "无 Sim/未对齐 → 如实隐藏");

            driver.Dispose();
        }

        [Test]
        [Category(TestCategory.Contract)]
        public void 倒计时_隐藏后再显按新读数重写()
        {
            var (root, text) = BuildTimer();
            var stub = new ClockStub { Clock = new BattleMatchClockFacts(SimMatchPhase.Running, 3600) };
            var driver = new BattleMatchTimerDriver(stub, root, text);

            driver.Tick();
            Assert.AreEqual("01:00", text.text);

            stub.Clock = new BattleMatchClockFacts(SimMatchPhase.Unmanaged, 0);
            driver.Tick();
            Assert.IsFalse(root.gameObject.activeSelf, "隐藏阶段");

            stub.Clock = new BattleMatchClockFacts(SimMatchPhase.Running, 1800);
            driver.Tick();
            Assert.IsTrue(root.gameObject.activeSelf, "再显");
            Assert.AreEqual("00:30", text.text, "再显必按新秒值重写（隐藏期间旧值是脏的）");

            driver.Dispose();
        }
    }
}
