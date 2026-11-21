using System;
using System.Collections.Generic;
using Xunit;
using LiteFramework.Core.Fsm;
using LiteFramework.Core.Fsm.Spec;
using LiteFramework.Core.Logging;
namespace LiteFramework.Tests
{
    /// <summary>
    /// 层级状态机（HSM）`HierarchicalStageMachine&lt;TId, TReq&gt;`。
    /// </summary>
    public sealed class HierarchicalStageMachineTests
    {
        private enum Id { Boot, Main, Lobby, Match, Battle, Ongoing, Result, Error }

        private readonly struct Req
        {
            public readonly int Value;
            public Req(int value) => Value = value;
        }

        private sealed class Stage : IStage<Id, Req>
        {
            private readonly List<string> _log;
            private readonly string _tag;

            public int Enter, Leave, Update, LastReq;
            public Action OnEnterHook, OnUpdateHook, OnLeaveHook;

            public Stage(List<string> log, string tag) { _log = log; _tag = tag; }

            public void OnInit(IStageHost<Id, Req> m) { }
            public void OnEnter(IStageHost<Id, Req> m, in Req req)
            {
                Enter++; LastReq = req.Value; _log.Add("+" + _tag); OnEnterHook?.Invoke();
            }
            public void OnUpdate(IStageHost<Id, Req> m, float s)
            {
                Update++; _log.Add("u" + _tag); OnUpdateHook?.Invoke();
            }
            public void OnLeave(IStageHost<Id, Req> m)
            {
                Leave++; _log.Add("-" + _tag); OnLeaveHook?.Invoke();
            }
        }

        private sealed class Fixture
        {
            public readonly List<string> Log = new List<string>();
            public readonly Stage Boot, Main, Lobby, Match, Battle, Ongoing, Result, Error;
            public readonly HierarchicalStageMachine<Id, Req> Machine;

            public Fixture(HistoryMode mainHistory = HistoryMode.Shallow, HistoryMode battleHistory = HistoryMode.Deep)
            {
                Boot = new Stage(Log, "Boot");
                Main = new Stage(Log, "Main");
                Lobby = new Stage(Log, "Lobby");
                Match = new Stage(Log, "Match");
                Battle = new Stage(Log, "Battle");
                Ongoing = new Stage(Log, "Ongoing");
                Result = new Stage(Log, "Result");
                Error = new Stage(Log, "Error");

                Machine = new HierarchicalStageMachine<Id, Req>("hsm",
                    stages: new (Id, IStage<Id, Req>)[]
                    {
                        (Id.Boot, Boot), (Id.Main, Main), (Id.Lobby, Lobby), (Id.Match, Match),
                        (Id.Battle, Battle), (Id.Ongoing, Ongoing), (Id.Result, Result), (Id.Error, Error),
                    },
                    composites: new[]
                    {
                        new CompositeSpec<Id>(Id.Main, Id.Lobby, mainHistory, Id.Lobby, Id.Match, Id.Battle),
                        new CompositeSpec<Id>(Id.Battle, Id.Ongoing, battleHistory, Id.Ongoing, Id.Result),
                    });
            }
        }

        // ---- 建树校验 ----

        [Fact]
        public void HSM_InitialChild不在children_构造抛()
        {
            Assert.Throws<ArgumentException>(() =>
                new CompositeSpec<Id>(Id.Main, Id.Match, HistoryMode.None, Id.Lobby, Id.Battle));
        }

        // ---- 顺序语义（H1/H2/H3）----

        // ---- LCA 跨层降升（H5/H6）----

        [Fact]
        public void HSM_跨层降升_共同祖先之下先退后进()
        {
            var f = new Fixture();
            f.Machine.Start(Id.Main);                              // Main/Lobby
            f.Log.Clear();                                         // 只看本次事务的钩子顺序
            f.Machine.Request(Id.Result, new Req(5));
            f.Machine.Advance();

            // Main 是共同祖先 → 不重跑；Lobby 退出；Battle 进入后**直接进 Result**（显式目标优先于 InitialChild）
            Assert.Equal(new[] { "-Lobby", "+Battle", "+Result" }, f.Log);
            Assert.Equal(new[] { Id.Main, Id.Battle, Id.Result }, f.Machine.ActivePath);
            Assert.Equal(1, f.Main.Enter);                         // 祖先不重跑
            Assert.Equal(5, f.Result.LastReq);                     // payload 逐层传递同一 req
            Assert.Equal(1, f.Machine.TransitionCount);            // 一次事务（不是 4 次）
        }

        // ---- 历史（H8）----

        [Fact]
        public void HSM_浅历史_只恢复直接子态更深处用初始()
        {
            var f = new Fixture(HistoryMode.Shallow, HistoryMode.Shallow);
            f.Machine.Start(Id.Main);
            f.Machine.Request(Id.Result); f.Machine.Advance();      // Main/Battle/Result
            f.Machine.Request(Id.Lobby); f.Machine.Advance();       // 退出：Main 记 [Battle]，Battle 记 [Result]

            f.Machine.Request(Id.Battle); f.Machine.Advance();      // Main/ + Battle → Battle 有浅历史 → Ongoing? 
            // 浅历史只恢复 Battle 的直接子态 = Result（Battle 自己记的）→ 停在 Result
            Assert.Equal(new[] { Id.Main, Id.Battle, Id.Result }, f.Machine.ActivePath);
        }

        [Fact]
        public void HSM_深历史_恢复整条链()
        {
            var f = new Fixture(HistoryMode.Deep, HistoryMode.Deep);
            f.Machine.Start(Id.Main);
            f.Machine.Request(Id.Result); f.Machine.Advance();
            f.Machine.Request(Id.Lobby); f.Machine.Advance();

            f.Machine.Request(Id.Battle); f.Machine.Advance();
            Assert.Equal(new[] { Id.Main, Id.Battle, Id.Result }, f.Machine.ActivePath);   // 深历史整链回放
        }

        // ---- Reset（深→浅收尾 + 清历史）----

        [Fact]
        public void HSM_Reset_深到浅OnLeave_清路径与历史_可再次Start()
        {
            var f = new Fixture(HistoryMode.Shallow, HistoryMode.Deep);
            f.Machine.Start(Id.Main);                              // Main/Lobby
            f.Machine.Request(Id.Result); f.Machine.Advance();     // Main/Battle/Result
            Assert.Equal(3, f.Machine.ActivePath.Count);

            f.Log.Clear();
            f.Machine.Reset();
            Assert.Equal(new[] { "-Result", "-Battle", "-Main" }, f.Log);   // 深 → 浅（与 enter 的浅→深对称）
            Assert.Empty(f.Machine.ActivePath);
            Assert.False(f.Machine.Started);
            Assert.False(f.Machine.HasPending);

            // 历史已清 → 重新 Start 后回到 Main 的 InitialChild（Lobby），而不是上次的 Battle/Result
            f.Machine.Start(Id.Main);
            Assert.Equal(new[] { Id.Main, Id.Lobby }, f.Machine.ActivePath);
        }

        // ---- H10：7 条传统语义 ----

        [Fact]
        public void HSM_帧末应用_OnUpdate之后才算迁移()
        {
            var f = new Fixture();
            f.Machine.Start(Id.Main);
            f.Main.OnUpdateHook = () => f.Machine.Request(Id.Match);
            f.Log.Clear();

            f.Machine.Tick(0.1f);
            Assert.Equal(new[] { "uMain", "uLobby", "-Lobby", "+Match" }, f.Log);
            //                                                  ^ 退出在 OnUpdate 之后
            Assert.Equal(Id.Match, f.Machine.Current);
            Assert.Equal(0f, f.Machine.StageTime, 5);
        }

        [Fact]
        public void HSM_同帧多次请求_last_wins()
        {
            var f = new Fixture();
            f.Machine.Start(Id.Main);
            f.Main.OnUpdateHook = () =>
            {
                f.Machine.Request(Id.Match, new Req(1));
                f.Machine.Request(Id.Battle, new Req(2));
            };
            f.Machine.Tick(0.1f);
            Assert.Equal(new[] { Id.Main, Id.Battle, Id.Ongoing }, f.Machine.ActivePath);
            Assert.Equal(2, f.Ongoing.LastReq);                        // payload 也 last-wins
            Assert.Equal(0, f.Match.Enter);
        }

        [Fact]
        public void HSM_OnEnter内请求_挂下次Advance()
        {
            var f = new Fixture();
            f.Machine.Start(Id.Main);
            f.Match.OnEnterHook = () => f.Machine.Request(Id.Lobby);

            f.Machine.Request(Id.Match); f.Machine.Advance();
            Assert.Equal(Id.Match, f.Machine.Current);
            Assert.True(f.Machine.HasPending);                         // OnEnter 内请求挂起

            f.Machine.Tick(0.1f);                                      // Match 先收一次 OnUpdate，帧末才切
            Assert.Equal(1, f.Match.Update);
            Assert.Equal(Id.Lobby, f.Machine.Current);
        }

        [Fact]
        public void HSM_OnLeave内改道_抛()
        {
            var f = new Fixture();
            f.Machine.Start(Id.Main);
            f.Lobby.OnLeaveHook = () => f.Machine.Request(Id.Boot);
            f.Machine.Request(Id.Match);
            Assert.Throws<InvalidOperationException>(() => f.Machine.Advance());
        }

        // ---- 异常中断（不回滚）----

        [Fact]
        public void HSM_事务中途抛_保留已完成部分并标记中断()
        {
            var f = new Fixture();
            f.Machine.Start(Id.Main);                                  // Main/Lobby
            f.Lobby.OnLeaveHook = () => throw new InvalidOperationException("boom");
            f.Machine.Request(Id.Match);

            Assert.Throws<InvalidOperationException>(() => f.Machine.Advance());
            Assert.True(f.Machine.Interrupted);
            Assert.Equal(Id.Match, f.Machine.InterruptedTarget);
            // 语义：**抛出 OnLeave 的那一层视为"未完成退出"而保留**（可重试），已成功退出的层才移除
            Assert.Equal(new[] { Id.Main, Id.Lobby }, f.Machine.ActivePath);
            Assert.Equal(Id.Lobby, f.Machine.Current);                   // 仍停在未成功退出的层

            f.Lobby.OnLeaveHook = null;                                 // 摘掉毒钩子
            f.Machine.Request(Id.Match);                                // 恢复：可继续推进
            f.Machine.Advance();
            Assert.False(f.Machine.Interrupted);
            Assert.Equal(Id.Match, f.Machine.Current);
        }

        // ---- flat 与 HSM 对拍（退化形态一致性）----

        [Fact]
        public void 对拍_flat与HSM单层_帧末应用与last_wins一致()
        {
            // flat：A → (同帧请求 B、C) → C
            var la = new FlatStage(); var lb = new FlatStage(); var lc = new FlatStage();
            var flat = new StageMachine<Id, Req>("f", (Id.Lobby, la), (Id.Match, lb), (Id.Battle, lc));
            flat.Start(Id.Lobby);
            la.OnUpdateHook = () => { flat.Request(Id.Match); flat.Request(Id.Battle); };
            flat.Tick(0.1f);

            // HSM：同结构（无复合态 → 三个平级根）
            var ha = new Stage(new List<string>(), "a"); var hb = new Stage(new List<string>(), "b"); var hc = new Stage(new List<string>(), "c");
            var hsm = new HierarchicalStageMachine<Id, Req>("h",
                new (Id, IStage<Id, Req>)[] { (Id.Lobby, ha), (Id.Match, hb), (Id.Battle, hc) },
                composites: Array.Empty<CompositeSpec<Id>>());
            hsm.Start(Id.Lobby);
            ha.OnUpdateHook = () => { hsm.Request(Id.Match); hsm.Request(Id.Battle); };
            hsm.Tick(0.1f);

            Assert.Equal(flat.Current, hsm.Current);
            Assert.Equal(lc.Enter, hc.Enter);
            Assert.Equal(lb.Enter, hb.Enter);
            Assert.Equal(la.Update, ha.Update);
        }

        private sealed class FlatStage : IStage<Id, Req>
        {
            public int Enter, Leave, Update;
            public Action OnUpdateHook;
            public void OnInit(IStageHost<Id, Req> m) { }
            public void OnEnter(IStageHost<Id, Req> m, in Req req) => Enter++;
            public void OnUpdate(IStageHost<Id, Req> m, float s) { Update++; OnUpdateHook?.Invoke(); }
            public void OnLeave(IStageHost<Id, Req> m) => Leave++;
        }

    }
}
