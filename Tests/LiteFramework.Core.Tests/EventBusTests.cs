using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using LiteFramework.Core.Event;
using Xunit;

namespace LiteFramework.Tests
{
    public sealed class EventBusTests
    {
        private sealed class PingEvent { public int Value; }
        private struct PingSignal { public int Value; }

        [Fact]
        public void Publish_按注册序同步派发_注销后不再收到()
        {
            using var bus = new EventBus();
            var order = new List<int>();
            IEventSubscription s1 = bus.Subscribe<PingEvent>(e => order.Add(e.Value * 10 + 1));
            bus.Subscribe<PingEvent>(e => order.Add(e.Value * 10 + 2));

            bus.Publish(new PingEvent { Value = 1 });
            Assert.Equal(new[] { 11, 12 }, order);
            Assert.Equal(2, bus.SubscriberCount<PingEvent>());

            s1.Dispose();
            Assert.True(s1.IsDisposed);
            Assert.Equal(1, bus.SubscriberCount<PingEvent>());

            bus.Publish(new PingEvent { Value = 2 });
            Assert.Equal(new[] { 11, 12, 22 }, order);
        }

        [Fact]
        public void Publish_派发中注销自己_不影响当轮快照()
        {
            using var bus = new EventBus();
            int calls = 0;
            IEventSubscription sub = null;
            sub = bus.Subscribe<PingEvent>(_ => { calls++; sub.Dispose(); });
            bus.Subscribe<PingEvent>(_ => calls += 10);

            bus.Publish(new PingEvent());
            bus.Publish(new PingEvent());
            Assert.Equal(21, calls);
        }

        [Fact]
        public void Publish_单订阅者异常不中断后续订阅者()
        {
            using var bus = new EventBus();
            int after = 0;
            bus.Subscribe<PingEvent>(_ => throw new InvalidOperationException("boom"));
            bus.Subscribe<PingEvent>(_ => after++);

            bus.Publish(new PingEvent());
            Assert.Equal(1, after);
        }

        [Fact]
        public void Publish_重入环达到上限时安全中止()
        {
            using var bus = new EventBus();
            int count = 0;
            bus.Subscribe<PingEvent>(e =>
            {
                count++;
                bus.Publish(e);
            });

            bus.Publish(new PingEvent());
            Assert.Equal(16, count);
        }

        [Fact]
        public void PublishSignal_按注册序零拷贝派发且异常上抛()
        {
            using var bus = new EventBus();
            int sum = 0;
            IEventSubscription sub = bus.SubscribeSignal<PingSignal>((in PingSignal s) => sum += s.Value);
            bus.PublishSignal(new PingSignal { Value = 7 });
            Assert.Equal(7, sum);

            sub.Dispose();
            bus.PublishSignal(new PingSignal { Value = 5 });
            Assert.Equal(7, sum);

            bus.SubscribeSignal<PingSignal>((in PingSignal _) => throw new InvalidOperationException("signal-boom"));
            Assert.Throws<InvalidOperationException>(() => bus.PublishSignal(new PingSignal { Value = 1 }));
        }

        [Fact]
        public void Dispose后_再调用抛ObjectDisposedException_句柄标记已释放()
        {
            var bus = new EventBus();
            IEventSubscription sub = bus.Subscribe<PingEvent>(_ => { });
            bus.Dispose();

            Assert.True(bus.IsDisposed);
            Assert.True(sub.IsDisposed);
            Assert.Throws<ObjectDisposedException>(() => bus.Publish(new PingEvent()));
            Assert.Throws<ObjectDisposedException>(() => bus.Subscribe<PingEvent>(_ => { }));
            Assert.Throws<ObjectDisposedException>(() => bus.PublishSignal(new PingSignal()));
            sub.Dispose(); // 幂等不抛
        }

        [Fact]
        public void 非构造线程访问_抛InvalidOperationException()
        {
            using var bus = new EventBus();
            Exception caught = null;
            var t = new System.Threading.Thread(() =>
            {
                try { bus.Publish(new PingEvent()); }
                catch (Exception ex) { caught = ex; }
            });
            t.Start();
            t.Join();
            Assert.IsType<InvalidOperationException>(caught);
        }
    }
}
