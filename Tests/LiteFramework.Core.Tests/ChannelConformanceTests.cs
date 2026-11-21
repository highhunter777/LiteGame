using System;
using Xunit;
using LiteFramework.Core.Event;


namespace LiteFramework.Tests
{
    /// <summary>两条通道（class 事实 / struct 信号）共用的语义契约；差异项单列。</summary>
    [Collection("CoreStatic")]
    public sealed class ChannelConformanceTests
    {
        private sealed class ProbeEvent { public int Value; }

        private struct ProbeSignal { public int Value; }

        private sealed class Probe
        {
            private readonly EventBus _bus;
            private readonly bool _isSignal;

            public Probe(bool isSignal) { _bus = new EventBus(); _isSignal = isSignal; }

            public IEventSubscription Subscribe(Action<int> onValue, int priority = 0)
                => _isSignal
                    ? _bus.SubscribeSignal<ProbeSignal>((in ProbeSignal s) => onValue(s.Value), priority)
                    : _bus.Subscribe<ProbeEvent>(e => onValue(e.Value), priority);

            public void Publish(int value)
            {
                if (_isSignal) _bus.PublishSignal(new ProbeSignal { Value = value });
                else _bus.Publish(new ProbeEvent { Value = value });
            }
        }

        [Fact]
        public void 事实通道_订阅者异常被吞并_后续订阅者仍收到()
        {
            var bus = new EventBus();
            int after = 0;
            bus.Subscribe<ProbeEvent>(_ => throw new InvalidOperationException("boom"));
            bus.Subscribe<ProbeEvent>(_ => after++);

            bus.Publish(new ProbeEvent());
            Assert.Equal(1, after);
        }

        [Fact]
        public void 信号通道_订阅者异常上抛_后续订阅者不再收到()
        {
            var bus = new EventBus();
            int after = 0;
            bus.SubscribeSignal<ProbeSignal>((in ProbeSignal _) => throw new InvalidOperationException("boom"));
            bus.SubscribeSignal<ProbeSignal>((in ProbeSignal _) => after++);

            Assert.Throws<InvalidOperationException>(() => bus.PublishSignal(new ProbeSignal()));
            Assert.Equal(0, after);
        }

        [Fact]
        public void 通道_派发中注销自己_当轮快照不崩()
        {
            var bus = new EventBus();
            int calls = 0;
            IEventSubscription sub = null;
            sub = bus.SubscribeSignal<ProbeSignal>((in ProbeSignal _) => { calls++; sub.Dispose(); });

            bus.PublishSignal(new ProbeSignal());
            bus.PublishSignal(new ProbeSignal());
            Assert.Equal(1, calls);
        }
    }
}
