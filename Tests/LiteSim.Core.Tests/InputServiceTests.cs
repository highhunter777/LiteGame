using LiteMath;
using LiteGame.Battle.Combat.Input.Logic;
using LiteSim.Input;
using System;
using LiteSim;
using Xunit;
using LiteGame.Battle.Combat.Input;

namespace LiteSim.Tests
{
    /// <summary>
    /// 输入服务（《角色状态与动作专项设计》§3"输入三件"；《联机战斗演示专项设计》§5"输入和三个门"） 的 L1 覆盖。
    /// </summary>
    public class InputServiceTests
    {
        /// <summary>可编程设备源替身（不引 UnityEngine，纯数据）。</summary>
        private sealed class FakeSource : IIntentSource
        {
            public SimInputFrame Next;
            public int SampleCount;
            public SimVector3 LastOrigin;
            public bool HasOrigin;

            public string Name => "fake";

            public IntentSample Sample(in SimVector3 localPos)
            {
                SampleCount++;
                LastOrigin = localPos;
                HasOrigin = true;
                return new IntentSample(Next);
            }
        }

        /// <summary>永远"没采到"的设备源（区分 None 与"采到空意图"——见 IntentSample 注释）。</summary>
        private sealed class NothingSource : IIntentSource
        {
            public string Name => "nothing";
            public IntentSample Sample(in SimVector3 localPos) => IntentSample.None;
        }

        private static SimInputFrame Move(float x, float z) => new SimInputFrame { MoveX = x, MoveZ = z };

        // ---- 上下文门 ----

        [Fact]
        public void 上下文门_拦下时本帧输入为空且照常上行_预测与权威兜底同值()
        {
            var service = new InputService();
            var source = new FakeSource { Next = Move(0f, 1f) };
            service.SetSource(source);
            bool modalOpen = false;
            service.RegisterBlocker(new InputBlocker.BlockerKey("ui.modal", "模态打开"), () => modalOpen);

            service.SampleOnRenderFrame(default);             // 渲染帧 1：放行，采到"向前"
            Assert.Equal(1f, service.Pending.MoveZ);
            Assert.True(service.TryTakeForSend(out _));        // 生产序：每渲染帧 Sample → Tick 内上行（消费开闸标记）

            modalOpen = true;
            service.SampleOnRenderFrame(default);             // 渲染帧 2：拦下
            // 拦下 = 本帧没有战斗输入——空意图（不保持旧值）。
            // 服务器对缺席帧按空输入兜底执行，本地必须同读零，否则"本地在动、权威已停"每份快照回拉。
            Assert.Equal(0f, service.Pending.MoveZ);
            Assert.Equal(1, service.SampleDiposedByGate);
            Assert.True(service.TryTakeForPrediction(2, out SimInputFrame predicted), "拦下帧照常有输入结论（空）");
            Assert.Equal(0f, predicted.MoveZ);
            Assert.True(service.TryTakeForSend(out SimInputFrame sent), "拦下帧照常上行——空意图包同样携带 ackSnapshot");
            Assert.Equal(0f, sent.MoveZ);

            modalOpen = false;
            service.SampleOnRenderFrame(default);             // 渲染帧 3：UI 关掉即恢复采样（采样先于预测，无凭空零帧）
            Assert.False(service.IsBlocked);
            Assert.Equal(2, source.SampleCount);
            Assert.Equal(1f, service.Pending.MoveZ);
        }

        [Fact]
        public void 上下文门_同名登记是覆盖而非重名报错_注销按名生效()
        {
            var service = new InputService();
            service.SetSource(new FakeSource());
            bool first = true;
            Assert.True(service.RegisterBlocker(new InputBlocker.BlockerKey("x", "旧"), () => first));
            Assert.False(service.RegisterBlocker(new InputBlocker.BlockerKey("x", "新"), () => false));

            Assert.Equal(1, service.BlockerCount);
            service.SampleOnRenderFrame(default);
            Assert.False(service.IsBlocked);                   // 取的是新登记的那条

            Assert.True(service.UnregisterBlocker("x"));
            Assert.False(service.UnregisterBlocker("x"));
            Assert.Equal(0, service.BlockerCount);
        }

        // ---- 采样节流与上行 ----

        [Fact]
        public void 采样_每渲染帧只采一次_重复调用不重采()
        {
            var service = new InputService();
            var source = new FakeSource { Next = Move(0f, 1f) };
            service.SetSource(source);

            service.SampleOnRenderFrame(default);
            service.SampleOnRenderFrame(default);

            Assert.Equal(1, source.SampleCount);
        }

        [Fact]
        public void 上行_每渲染帧一份结论_同一帧只报一次()
        {
            var service = new InputService();
            var source = new FakeSource { Next = Move(0.5f, 0f) };
            service.SetSource(source);

            Assert.False(service.TryTakeForSend(out _));        // 从未采样过 = 无结论不上行

            service.SampleOnRenderFrame(default);
            Assert.True(service.TryTakeForSend(out SimInputFrame sent));
            Assert.Equal(0.5f, sent.MoveX);
            Assert.False(service.TryTakeForSend(out _));        // 同一帧不重复上行

            service.SampleOnRenderFrame(default);               // 新渲染帧重新开闸
            Assert.True(service.TryTakeForSend(out _));
        }

        [Fact]
        public void 采样_非有限分量被清零_NAN不进入预测()
        {
            var service = new InputService();
            var source = new FakeSource
            {
                Next = new SimInputFrame { MoveX = float.NaN, MoveZ = 1f, AimPointX = float.PositiveInfinity, AimPointZ = 0f },
            };
            service.SetSource(source);

            service.SampleOnRenderFrame(default);

            Assert.Equal(0f, service.Pending.MoveX);
            Assert.Equal(1f, service.Pending.MoveZ);            // 合法分量不受影响
            Assert.Equal(0f, service.Pending.AimPointX);        // 非有限瞄准点清零 = 无点
        }

        // ---- 帧边界门 ----

        [Fact]
        public void 帧边界门_同一逻辑帧只消费一次_追帧不产生额外输入()
        {
            var service = new InputService();
            service.SetSource(new FakeSource { Next = Move(0f, 1f) });
            service.SampleOnRenderFrame(default);

            Assert.True(service.TryTakeForPrediction(7, out SimInputFrame first));
            Assert.Equal(1f, first.MoveZ);
            Assert.False(service.TryTakeForPrediction(7, out _));    // 同一逻辑帧重复取用 = 不取

            Assert.True(service.TryTakeForPrediction(8, out _));     // 下一逻辑帧可再取（沿用待用意图）
        }

        // ---- 复位 ----

        [Fact]
        public void 复位_Reset清派发状态但保留拦截源与设备源()
        {
            var service = new InputService();
            var source = new FakeSource { Next = Move(0f, 1f) };
            service.SetSource(source);
            bool modalOpen = false;
            service.RegisterBlocker(new InputBlocker.BlockerKey("ui.modal", "模态打开"), () => modalOpen);
            service.SampleOnRenderFrame(default);
            Assert.True(service.TryTakeForPrediction(3, out _));    // 第 3 帧已消费

            service.Reset();

            Assert.False(service.TryTakeForPrediction(3, out _));   // 派发状态已清（不像已消费过）
            Assert.Equal(1, service.BlockerCount);                  // 拦截源保留
            Assert.Same(source, service.Source);                    // 设备源保留
        }

        [Fact]
        public void 复位_ResetAll清干净一切()
        {
            var service = new InputService();
            service.SetSource(new FakeSource());
            service.RegisterBlocker(new InputBlocker.BlockerKey("ui.modal", "模态打开"), () => true);
            service.SampleOnRenderFrame(default);

            service.ResetAll();

            Assert.Equal(0, service.BlockerCount);
            Assert.Null(service.Source);
            Assert.Equal(0, service.SampleDiposedByGate);
            Assert.Equal(0, service.SampleWithNoSource);
            Assert.False(service.IsBlocked);
            Assert.Null(service.BlockedByName);
        }
    }

    /// <summary>拦截源注册表本身的边界（与 <see cref="InputServiceTests"/> 分开：本类只测门的多路裁决）。</summary>
    public class IntentGateTests
    {
        [Fact]
        public void 门_容量上限显性失败_不静默丢弃()
        {
            var gate = new InputBlocker();
            for (int i = 0; i < InputBlocker.MaxBlockers; i++)
                gate.Register(new InputBlocker.BlockerKey("k" + i, ""), () => false);

            Assert.Equal(InputBlocker.MaxBlockers, gate.Count);
            Assert.Throws<InvalidOperationException>(
                () => gate.Register(new InputBlocker.BlockerKey("overflow", ""), () => false));
        }

        [Fact]
        public void 门_求值可重复调用_条件按当次求值结果为准()
        {
            var gate = new InputBlocker();
            bool flag = false;
            gate.Register(new InputBlocker.BlockerKey("f", ""), () => flag);

            Assert.False(gate.Evaluate());
            flag = true;
            Assert.True(gate.Evaluate());
            Assert.Equal("f", gate.BlockedBy.Value.Name);
            flag = false;
            Assert.False(gate.Evaluate());
            Assert.Null(gate.BlockedBy);
        }

    }
}
