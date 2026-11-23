using System;
using System.Collections.Generic;
using System.Threading;
using System.Collections;
using LiteFramework.Core.Logging;

namespace LiteFramework.Core.Scope
{
    /// <summary>
    /// 客户端作用域原语：Cancellation、Disposable 和 资源租约的 **LIFO 释放**。
    /// </summary>
    public sealed class ClientScope : IDisposable
    {
        private readonly object _gate = new object();
        private readonly List<IDisposable> _owned = new List<IDisposable>();
        private readonly CancellationTokenSource _cts;
        private bool _disposed;

        /// <summary>作用域名（诊断/日志定位用，非唯一键）。</summary>
        public string Name { get; }

        /// <summary>本作用域的取消令牌：Cancel/Dispose/父级取消都会使其失效。</summary>
        public CancellationToken Token { get; }

        /// <summary>父作用域（null = 根）。仅作诊断链路展示，不做双向引用。</summary>
        public ClientScope Parent { get; }

        /// <summary>已登记未释放的资源数（诊断/测试断言用）。</summary>
        public int OwnedCount { get { lock (_gate) { return _owned.Count; } } }

        /// <summary>是否已完成释放（幂等标记）。</summary>
        public bool IsDisposed { get { lock (_gate) { return _disposed; } } }

        /// <summary>聚合释放期捕获的异常（按释放顺序；不抛出——上报语义）。</summary>
        public IReadOnlyList<Exception> DisposeFailures { get { lock (_gate) { return _disposeFailures; } } }
        private readonly List<Exception> _disposeFailures = new List<Exception>();

        public ClientScope(string name, ClientScope parent = null, CancellationToken externalCancellationToken = default)
        {
            Name = name ?? throw new ArgumentNullException(nameof(name));
            Parent = parent;

            if (parent != null && externalCancellationToken != default)
                throw new ArgumentException("父作用域与外部令牌不可同时指定（取消来源必须唯一可解释）", nameof(externalCancellationToken));

            if (parent != null)
            {
                _cts = CancellationTokenSource.CreateLinkedTokenSource(parent.Token);
            }
            else if (externalCancellationToken != default)
            {
                _cts = CancellationTokenSource.CreateLinkedTokenSource(externalCancellationToken);
            }
            else
            {
                _cts = new CancellationTokenSource();
            }

            Token = _cts.Token;
        }

        /// <summary>创建子作用域（五层 Scope 树的建树语法糖）：
        /// 子 Scope 链接父级 CTS（父取消级联子），子 Dispose 不影响父。</summary>
        public ClientScope CreateChild(string childName)
        {
            return new ClientScope(childName, this);
        }

        /// <summary>登记一个可释放资源（返回资源本身，便于链式使用）。
        /// **按引用去重**：已登记过同一实例则跳过（同一对象经多个类型键/多个消费者暴露时只释放一次）。
        /// 已释放后登记：立即释放并抛 <see cref="ObjectDisposedException"/>（登记进已死作用域 = 生命周期错误，必须显性失败）。</summary>
        public T Register<T>(T disposable) where T : IDisposable
        {
            if (disposable == null) throw new ArgumentNullException(nameof(disposable));
            lock (_gate)
            {
                if (_disposed)
                {
                    disposable.Dispose();
                    throw new ObjectDisposedException(nameof(ClientScope), $"作用域 {Name} 已释放——登记进已死作用域的资源被就地释放");
                }
                for (int i = 0; i < _owned.Count; i++)
                    if (ReferenceEquals(_owned[i], disposable)) return disposable;   // 同引用：只登记一次
                _owned.Add(disposable);
            }
            return disposable;
        }

        /// <summary>主动取消本作用域（不释放资源——释放只走 Dispose；取消只切断异步）。</summary>
        public void Cancel()
        {
            try { _cts.Cancel(); }
            catch (ObjectDisposedException) { }
        }

        /// <summary>
        /// 逆序释放全部登记资源并取消令牌。单项异常不阻断其余（聚合进 <see cref="DisposeFailures"/>）；
        /// 幂等；释放顺序 = 登记逆序（LIFO）。
        /// </summary>
        public void Dispose()
        {
            List<IDisposable> toRelease;
            lock (_gate)
            {
                if (_disposed) return;
                _disposed = true;
                toRelease = new List<IDisposable>(_owned);
                _owned.Clear();
            }

            try { _cts.Cancel(); }
            catch (ObjectDisposedException) { }
            catch (Exception ex) { lock (_gate) _disposeFailures.Add(ex); }

            for (int i = toRelease.Count - 1; i >= 0; i--)
            {
                try
                {
                    toRelease[i].Dispose();
                }
                catch (Exception ex)
                {
                    lock (_gate) _disposeFailures.Add(ex);
                }
            }

            _cts.Dispose();
        }
    }

    /// <summary>
    /// 委托式可释放对象：把一段清理动作包装成 <see cref="IDisposable"/>。
    /// </summary>
    public sealed class DelegatedDisposable : IDisposable
    {
        private Action _onDispose;

        public DelegatedDisposable(Action onDispose)
        {
            _onDispose = onDispose ?? throw new ArgumentNullException(nameof(onDispose));
        }

        public void Dispose()
        {
            Action action = _onDispose;
            if (action == null) return;
            _onDispose = null;              // 幂等：只执行一次
            action();
        }
    }

    public sealed class SubscriptionBag : IDisposable
    {
        private List<Action> _items;   // 惰性分配：零订阅的袋子零 List 开销
        private bool _disposed;

        /// <summary>当前未释放的订阅数（0 = 袋子干净）。供归还点断言与 DevHud 观测（订阅数单调增长 = 泄漏信号）。</summary>
        public int Count => _items?.Count ?? 0;

        /// <summary>是否已释放（释放后 Add 抛 ObjectDisposedException）。</summary>
        public bool IsDisposed => _disposed;

        public void Add(Action unsubscribe)
        {
            if (unsubscribe == null) throw new ArgumentNullException(nameof(unsubscribe));
            if (_disposed) throw new ObjectDisposedException(nameof(SubscriptionBag));
            (_items ??= new List<Action>(4)).Add(unsubscribe);
        }

        /// <summary>主流订阅句柄形态：直接收纳 IDisposable（事件总线 Subscribe 的返回值）。</summary>
        public void Add(IDisposable subscription)
        {
            if (subscription == null) throw new ArgumentNullException(nameof(subscription));
            Add(subscription.Dispose);
        }

        public void Dispose()
        {
            if (_disposed) return;                 // 幂等：靠标志位，不靠列表空判
            _disposed = true;                      // 先置位：委托执行期间的重入 Add 当场被拦
            if (_items == null) return;

            var items = _items;
            _items = null;                         // 先摘走再遍历：遍历期间无人能改这份列表
            for (int i = items.Count - 1; i >= 0; i--)   // 逆序 = 注册的对称栈式清理
            {
                try { items[i](); }
                    catch (Exception e)
                    {
                        Log.Error(e, "Dispose 单个 Subscribe 失败", LogTag.SubscriptionBag);   // 单个失败不中断其余
                    }
            }
        }
    }
}
