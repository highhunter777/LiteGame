using System;
using System.Collections.Generic;
using System.Threading;

namespace LiteFramework
{
    /// <summary>
    /// 启动装配上下文：产物的唯一登记/取件面（服务容器 + 装配账本）。
    /// 同类型同引用可重复暴露，换引用当场拒绝；业务运行期只持注入的能力。
    /// </summary>
    public sealed class ClientContext
    {
        private int _assemblySealed;
        private readonly AssemblyLedger _ledger = new AssemblyLedger();

        /// <summary>装配面是否已密封（全部单元成功，或启动失败/取消的回滚结束）。</summary>
        public bool IsAssemblySealed => Volatile.Read(ref _assemblySealed) != 0;

        internal void SealAssembly() => Interlocked.Exchange(ref _assemblySealed, 1);

        public ServiceContainer Services { get; }

        /// <summary>Host 持有的根作用域（根取消源；长生命周期资源登记于此）。</summary>
        public ClientScope RootScope { get; }

        public ClientContext(ClientScope rootScope)
        {
            RootScope = rootScope ?? throw new ArgumentNullException(nameof(rootScope));
            Services = new ServiceContainer(rootScope);
            Services.RegisterInstance(new FrameSchedule(Services), ServiceOwnership.ContainerOwned);
            Services.RegisterInstance(Services);
            Services.RegisterInstance(rootScope);
            _ledger.RecordProvider(typeof(FrameSchedule), AssemblyLedger.FrameworkProvider);
            _ledger.RecordProvider(typeof(ServiceContainer), AssemblyLedger.FrameworkProvider);
            _ledger.RecordProvider(typeof(ClientScope), AssemblyLedger.FrameworkProvider);
        }

        /// <summary>按类型登记产物（同类型重复登记即装配错误）。**仅装配期合法**：
        /// 全部单元成功（或启动回滚结束）后装配面密封，运行期调用即抛。</summary>
        public void Put<T>(T product) where T : class => Put(product, AssemblyLedger.FrameworkProvider);

        /// <summary>登记产物并记录提供方（装配报告来源；同型同引用重复暴露保留首个提供方）。</summary>
        internal void Put<T>(T product, string provider) where T : class
        {
            if (product == null) throw new ArgumentNullException(nameof(product));
            if (IsAssemblySealed)
                throw new InvalidOperationException($"装配已完成——运行期不得新增注册（{typeof(T).Name}）");
            if (!Services.IsSealed && Services.TryResolve<T>(out T existing) && ReferenceEquals(existing, product))
            {
                RecordProvider(typeof(T), provider);
                return;
            }
            Services.RegisterInstance(product);
            RecordProvider(typeof(T), provider);
        }

        /// <summary>按类型取产物；缺失返回 null（缺失 = 依赖顺序错误或未装配，由消费方决定 fail-fast 语义）。</summary>
        public T Get<T>() where T : class
        {
            return Services.TryResolve<T>(out T product) ? product : null;
        }

        /// <summary>按类型取产物；缺失即抛（fail-fast 依赖声明——比返回 null 后再 NRE 更可定位）。</summary>
        public T Require<T>() where T : class
        {
            T v = Get<T>();
            if (v == null) throw new InvalidOperationException($"ClientContext 缺少产物 {typeof(T).Name}（依赖顺序错误或未装配）");
            return v;
        }

        internal void RecordProvider(Type type, string provider) => _ledger.RecordProvider(type, provider);

        internal void RecordConsumer(Type type, string consumer)
        {
            if (IsAssemblySealed) return;                       // 运行期读取不入报告（报告密封后即定稿）
            _ledger.RecordConsumer(type, consumer);
        }

        /// <summary>构建装配报告（密封后调用一次；只读快照，不再随运行期变化）。</summary>
        internal AssemblyReport BuildReport(IReadOnlyList<string> order) => _ledger.Build(order);
    }
}