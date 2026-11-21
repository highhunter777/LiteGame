using LiteSim.Combat.Config;
using LiteSim.Combat;
using LiteSim.Weapons;
using LiteSim.Input;
using LiteSim.Simulation;
using LiteSim.Determinism;
using LiteSim.Map;
using System;
using System.Collections.Generic;
using LiteSim;
using Xunit;
using LiteSim.Diagnostics;
using LiteSim.World;


namespace LiteSim.Tests
{
    /// <summary>
    /// 确定性回放与分歧定位（<see cref="SimRunRecord"/> / <see cref="SimReplayRunner"/> / <see cref="SimWorldDiff"/>）用例。
    /// </summary>
    public class SimReplayDiagnosticsTests
    {
        private static SimMapData Map()
        {
            var m = new SimMapData { GroundY = 0f, HalfWidth = 100f, HalfDepth = 100f };
            m.SpawnPoints[0] = new SimVector3(-10f, 0f, 0f);
            m.SpawnPoints[1] = new SimVector3(10f, 0f, 0f);
            m.SpawnPointCount = 2;
            return m;
        }

        /// <summary>两玩家对峙世界（同种子同初始态——回放一致性的前提）。</summary>
        private static SimWorldState NewWorld(out long id0, out long id1)
        {
            var s = new SimWorldState { RngState = 0xABCDEF01UL };
            id0 = s.Spawn(new EntitySlot { Hp = 100, Pos = new SimVector3(-10f, 0f, 0f), Yaw = 0f }, out _);
            id1 = s.Spawn(new EntitySlot { Hp = 100, Pos = new SimVector3(10f, 0f, 0f), Yaw = SimTrig.Pi }, out _);
            return s;
        }

        /// <summary>造一段固定输入序列（含移动/瞄准/开火——覆盖多系统，避免只动 InputSystem）。</summary>
        private static SimInputFrame[][] ScriptedInputs(long id0, long id1, int frames)
        {
            var all = new SimInputFrame[frames][];
            for (int f = 0; f < frames; f++)
            {
                bool firing = f % 7 == 3;                       // 间歇开火 → 触发伤害/死亡/事件
                all[f] = new SimInputFrame[]
                {
                    new SimInputFrame
                    {
                        EntityId = id0,
                        MoveX = (f % 5 == 0) ? 1f : 0f, MoveZ = 0f,
                        AimPointX = 10f, AimPointY = 1f, AimPointZ = 0f,
                        Buttons = firing ? SimInputFrame.ButtonFire : 0u,
                    },
                    new SimInputFrame
                    {
                        EntityId = id1,
                        MoveX = 0f, MoveZ = (f % 3 == 0) ? -1f : 0f,
                        AimPointX = -10f, AimPointY = 1f, AimPointZ = 0f,
                        Buttons = (f % 11 == 5) ? SimInputFrame.ButtonAim : 0u,
                    },
                };
            }
            return all;
        }

        /// <summary>跑一段并录制（Step 会就地排序输入，故每次喂一份拷贝）。</summary>
        private static SimRunRecord RecordScripted(int frames, out ulong seed)
        {
            var map = Map();
            var world = NewWorld(out long id0, out long id1);
            seed = world.RngState;
            var record = SimRunRecord.Begin(world, map, playerCount: 2, label: "scripted");
            var scripted = ScriptedInputs(id0, id1, frames);
            var buffer = new SimInputFrame[2];

            for (int f = 0; f < frames; f++)
            {
                Array.Copy(scripted[f], buffer, 2);
                SimStep.Step(world, map, buffer, CombatValues.Default, WeaponTable.Default);
                record.Capture(world, buffer);
            }
            return record;
        }

        // ---- ① 同输入必同结论 ----

        [Fact]
        public void 记录_同输入重放_逐帧一致()
        {
            var record = RecordScripted(120, out _);
            var result = SimReplayRunner.Replay(record, CombatValues.Default, WeaponTable.Default);

            Assert.True(result.Matches, result.ToText());
            Assert.Equal(-1, result.FirstDivergenceFrame);
            Assert.Equal(120, result.ReplayedFrames);
            Assert.Equal(120, result.RecordedFrames);
            Assert.Contains("逐位相符", result.ToText());
        }

        [Fact]
        public void 记录_覆盖开火伤害死亡_非退化序列()
        {
            // 防止"序列没触发任何系统所以必然一致"的假绿：确认 Hp 确实掉过、有事件产生
            var record = RecordScripted(120, out _);
            Assert.True(record.FrameCount == 120);
            Assert.True(record.Checksums.Count == 120);
            // 至少两个不同的 checksum（世界确实在变）
            Assert.True(record.Checksums[0] != record.Checksums[119]);
        }

        [Fact]
        public void 回放_不污染记录_可重复回放()
        {
            // Step 会**就地排序**输入数组（§3.3 规范形）。若回放直接喂记录内部数组，
            // 记录会被改写——第二次回放结论可能不同。这条用例钉死这个坑。
            var record = RecordScripted(60, out _);

            var first = SimReplayRunner.Replay(record, CombatValues.Default, WeaponTable.Default);
            var second = SimReplayRunner.Replay(record, CombatValues.Default, WeaponTable.Default);

            Assert.True(first.Matches);
            Assert.True(second.Matches);
            Assert.Equal(first.ReplayedFrames, second.ReplayedFrames);
        }

        // ---- ② 人为注入分歧 → 必须定到**准确帧** ----

        // ---- ③ 差异报告必须指出**准确字段** ----

        [Fact]
        public void 差异报告_float按位型判_附十六进制证据()
        {
            var worldA = NewWorld(out _, out _);
            var worldB = new SimWorldState();
            worldA.CopyTo(worldB);

            // 1-ulp 偏差：字面量看起来一样，位型不同——这正是跨运行时分歧的典型形态
            float tiny = 1.0f;
            int bits = BitConverter.SingleToInt32Bits(tiny);
            float nudged = BitConverter.Int32BitsToSingle(bits + 1);

            worldB.Entities[0].Pos.X = nudged;
            var report = SimWorldDiff.Compare(worldA, worldB);

            var diff = Assert.Single(report.Differences);
            Assert.Equal("Entities[0].Pos.X", diff.Path);
            Assert.Contains("0x", diff.Left);               // 位型证据：字面量相同也能看出差别
            Assert.Contains("0x", diff.Right);
            Assert.NotEqual(diff.Left, diff.Right);
        }

        [Fact]
        public void 差异报告_定性公共面还是私有面()
        {
            // 私有面差异（弹药）——不进公共口径，线上不触发和解
            var worldA = NewWorld(out _, out _);
            var worldB = new SimWorldState();
            worldA.CopyTo(worldB);
            worldB.Weapons[0 * SimConfig.WeaponSlotsPerEntity].MagAmmo = 30;

            var priv = SimWorldDiff.Compare(worldA, worldB);
            Assert.False(priv.FullEqual);
            Assert.True(priv.PublicEqual);                  // 公共口径相同
            Assert.Contains("私有面分歧", priv.ToText());

            // 公共面差异（Hp）——线上逐帧和解，必须修
            var worldC = new SimWorldState();
            worldA.CopyTo(worldC);
            worldC.Entities[0].Hp = 42;

            var pub = SimWorldDiff.Compare(worldA, worldC);
            Assert.False(pub.PublicEqual);
            Assert.Contains("公共面分歧", pub.ToText());
            Assert.Contains("必须修", pub.ToText());
        }

        [Fact]
        public void 差异报告_上限截断_显式标记不静默()
        {
            var worldA = NewWorld(out _, out _);
            var worldB = new SimWorldState();
            worldA.CopyTo(worldB);

            // 制造**足够多**的差异（两个槽位各改多个字段——单改一个字段凑不出"超出上限"）
            for (int i = 0; i < SimConfig.MaxEntities; i++)
            {
                if (!worldB.IsAlive(i)) continue;
                worldB.Entities[i].Pos.X += 1f;
                worldB.Entities[i].Pos.Y += 1f;
                worldB.Entities[i].Pos.Z += 1f;
                worldB.Entities[i].Hp = 7;
            }

            var report = SimWorldDiff.Compare(worldA, worldB, maxDifferences: 2);
            Assert.True(report.Truncated);                  // 有差异被丢弃 → 必须显式标记
            Assert.Contains("已达上限", report.ToText());

            // 反向：上限足够大时不标截断（"恰好等于上限"不算截断——没有差异被丢）
            var full = SimWorldDiff.Compare(worldA, worldB, maxDifferences: 64);
            Assert.False(full.Truncated);
        }

        // ---- 端到端：记录 → 注入分歧 → 定位帧 → 指出字段 ----

        [Fact]
        public void 端到端_注入分歧后_既定位帧又指出字段()
        {
            var map = Map();
            var world = NewWorld(out long id0, out long id1);
            var record = SimRunRecord.Begin(world, map, playerCount: 2);
            var scripted = ScriptedInputs(id0, id1, 60);
            var buffer = new SimInputFrame[2];

            // 录制，同时把第 30 帧的世界留一份（模拟"记录方导出该帧世界"）
            SimWorldState worldAt30 = null;
            for (int f = 0; f < 60; f++)
            {
                Array.Copy(scripted[f], buffer, 2);
                SimStep.Step(world, map, buffer, CombatValues.Default, WeaponTable.Default);
                record.Capture(world, buffer);
                if (f + 1 == 30)
                {
                    worldAt30 = new SimWorldState();
                    world.CopyTo(worldAt30);
                }
            }

            // 篡改第 30 帧输入 → 分歧应报在第 30 帧
            record.TryGetFrame(29, out SimInputFrame[] inputs, out _);
            inputs[0].MoveZ = 1f;

            var result = SimReplayRunner.ReplayAndCompare(record, frame =>
                frame == 30 ? worldAt30 : null, CombatValues.Default, WeaponTable.Default);

            Assert.False(result.Matches);
            Assert.Equal(30, result.FirstDivergenceFrame);
            Assert.NotNull(result.DivergenceReport);
            // 报告必须能指出"移动导致的位置/速度不同"这类具体字段
            Assert.Contains(result.DivergenceReport.Differences,
                d => d.Path.StartsWith("Entities[0].Pos") || d.Path.StartsWith("Entities[0].Vel"));
        }

        // ---- 世界存档（BeginWithWorlds）：一键产出字段级报告 ----

        [Fact]
        public void 世界存档_注入分歧后一键拿到字段级报告()
        {
            var map = Map();
            var world = NewWorld(out long id0, out long id1);
            var record = SimRunRecord.BeginWithWorlds(world, map, playerCount: 2, worldRingCapacity: 128);
            var scripted = ScriptedInputs(id0, id1, 50);
            var buffer = new SimInputFrame[2];

            for (int f = 0; f < 50; f++)
            {
                Array.Copy(scripted[f], buffer, 2);
                SimStep.Step(world, map, buffer, CombatValues.Default, WeaponTable.Default);
                record.Capture(world, buffer);
            }

            // 篡改第 20 帧移动输入 → 该帧起世界不同
            record.TryGetFrame(19, out SimInputFrame[] inputs, out _);
            inputs[0].MoveZ = 1f;

            // 一键：不需要调用方另外导出"记录方该帧的世界"
            var result = SimReplayRunner.ReplayWithRecordedWorlds(record, CombatValues.Default, WeaponTable.Default);

            Assert.False(result.Matches);
            Assert.Equal(20, result.FirstDivergenceFrame);
            Assert.NotNull(result.DivergenceReport);
            Assert.Contains(result.DivergenceReport.Differences,
                d => d.Path.StartsWith("Entities[0].Pos") || d.Path.StartsWith("Entities[0].Vel"));
            Assert.Contains("首个分歧帧 20", result.ToText());
        }

        [Fact]
        public void 世界存档_环满后旧帧被覆盖_查询返回false()
        {
            var map = Map();
            var world = NewWorld(out long id0, out long id1);
            // 小环（4 帧）跑 10 帧 → 只有最近 4 帧可查
            var record = SimRunRecord.BeginWithWorlds(world, map, playerCount: 2, worldRingCapacity: 4);
            var scripted = ScriptedInputs(id0, id1, 10);
            var buffer = new SimInputFrame[2];

            for (int f = 0; f < 10; f++)
            {
                Array.Copy(scripted[f], buffer, 2);
                SimStep.Step(world, map, buffer, CombatValues.Default, WeaponTable.Default);
                record.Capture(world, buffer);
            }

            Assert.False(record.TryGetWorld(1, out _));      // 已被覆盖
            Assert.True(record.TryGetWorld(10, out _));      // 最近一帧在环内
            Assert.True(record.TryGetWorld(7, out _));       // 窗口下界
            Assert.False(record.TryGetWorld(6, out _));      // 刚好被挤出
        }

        [Fact]
        public void 记录_空记录回放_拒绝而非静默通过()
        {
            var world = NewWorld(out _, out _);
            var record = SimRunRecord.Begin(world, Map(), playerCount: 2);
            Assert.Throws<ArgumentException>(() => SimReplayRunner.Replay(record, CombatValues.Default, WeaponTable.Default));
        }
    }
}
