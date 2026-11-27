using System;
using LiteFramework.Core.Clock;
using LiteFramework.Core.Scope;

namespace LiteFramework.Core.Event
{
    /// <summary>值型信号委托（in 传递，零拷贝；不参与 StrictMode 的无订阅告警）。</summary>
    public delegate void SignalHandler<T>(in T signal) where T : struct;

    /// <summary>
    /// 事件总线主端口：事实通道（class）+ 值型信号通道 + 领域事件队列 + 延迟/有界队列 + 生命周期。
    /// 作用域内由组合根持有并在 Scope 关闭时 Dispose。
    /// </summary>
    public interface IEventBus : ITickable, IDisposable
    {
        /// <summary>立即派发事实事件；事件所有权归调用方，总线不回收。</summary>
        void Publish<T>(T evt) where T : class;

        /// <summary>订阅事实事件；返回可释放的订阅句柄。</summary>
        IEventSubscription Subscribe<T>(Action<T> handler, int priority = 0) where T : class;

        /// <summary>立即派发值型信号；订阅者异常向调用方上抛并中断本次派发。</summary>
        void PublishSignal<T>(in T signal) where T : struct;

        /// <summary>订阅值型信号；同优先级保持注册序。</summary>
        IEventSubscription SubscribeSignal<T>(SignalHandler<T> handler, int priority = 0) where T : struct;

        bool IsDisposed { get; }

        /// <summary>排队上限；超出丢弃新事件并计数。</summary>
        int MaxQueued { get; }

        /// <summary>当前待派发的领域事件数量。</summary>
        int DomainQueuedCount { get; }

        /// <summary>延迟派发：到期帧由 Tick 驱动；delayFrames 最小 1。</summary>
        void PublishQueued<T>(T evt, int delayFrames = 1) where T : class;

        /// <summary>入队领域事件（可靠 FIFO，不静默丢弃）；由 <see cref="DrainDomainEvents"/> 或帧 <see cref="ITickable.Tick"/> 顺序排空。</summary>
        void PublishDomain<T>(T evt) where T : class;

        /// <summary>按 FIFO 排空领域事件队列（含同轮级联入队，受 <paramref name="maxSteps"/> 防环上限约束）；重入调用返回 0。</summary>
        int DrainDomainEvents(int maxSteps = 1024);

        /// <summary>默认按构建分流：编辑器/开发构建 true（未订阅事件告警），release false；运行时可覆盖。</summary>
        bool StrictMode { get; set; }
    }

    /// <summary>订阅句柄：Dispose 注销；幂等。IsDisposed 同时反映总线是否已释放。</summary>
    public interface IEventSubscription : IDisposable
    {
        bool IsDisposed { get; }
    }

    /// <summary>作用域/订阅袋托管扩展：订阅句柄随作用域或页面关闭自动注销。</summary>
    public static class EventBusExtensions
    {
        public static IEventSubscription Subscribe<T>(this IEventBus bus, ClientScope scope, Action<T> handler, int priority = 0)
            where T : class
        {
            if (bus == null) throw new ArgumentNullException(nameof(bus));
            if (scope == null) throw new ArgumentNullException(nameof(scope));
            return scope.Register(bus.Subscribe(handler, priority));
        }

        public static IEventSubscription SubscribeSignal<T>(this IEventBus bus, ClientScope scope, SignalHandler<T> handler, int priority = 0)
            where T : struct
        {
            if (bus == null) throw new ArgumentNullException(nameof(bus));
            if (scope == null) throw new ArgumentNullException(nameof(scope));
            return scope.Register(bus.SubscribeSignal(handler, priority));
        }

        public static IEventSubscription Subscribe<T>(this IEventBus bus, SubscriptionBag bag, Action<T> handler, int priority = 0)
            where T : class
        {
            if (bus == null) throw new ArgumentNullException(nameof(bus));
            if (bag == null) throw new ArgumentNullException(nameof(bag));
            IEventSubscription sub = bus.Subscribe(handler, priority);
            bag.Add(sub);
            return sub;
        }

        public static IEventSubscription SubscribeSignal<T>(this IEventBus bus, SubscriptionBag bag, SignalHandler<T> handler, int priority = 0)
            where T : struct
        {
            if (bus == null) throw new ArgumentNullException(nameof(bus));
            if (bag == null) throw new ArgumentNullException(nameof(bag));
            IEventSubscription sub = bus.SubscribeSignal(handler, priority);
            bag.Add(sub);
            return sub;
        }
    }

    /// <summary>通道非泛型标记（存储与统计用）——批2 追加诊断面成员。</summary>
    internal interface IEventChannel
    {
        int SubscriberCount { get; }
        Type EventType { get; }
        long PublishedCount { get; }
        long DispatchErrors { get; }

        /// <summary>清空全部订阅（总线 Dispose 用；句柄之后 Dispose 为 no-op）。</summary>
        void Clear();
    }
}
