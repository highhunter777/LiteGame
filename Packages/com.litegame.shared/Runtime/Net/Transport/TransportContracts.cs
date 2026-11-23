using System.Net;
using System;

namespace LiteNet.Transport
{
    /// <summary>
    /// 规范化远端地址（《商业级通用服务端框架总设计》§P0-6："Transport 必须提供规范化远端地址 和连接元数据后才可宣称实现"per-IP 限流））。
    /// </summary>
    public static class RemoteAddress
    {
        /// <summary>IPEndPoint → 规范化串（null 端点/地址返回 null）。</summary>
        public static string Normalize(IPEndPoint endpoint)
        {
            return endpoint == null ? null : Normalize(endpoint.Address);
        }

        /// <summary>IPAddress → 规范化串（null 返回 null）。</summary>
        public static string Normalize(IPAddress address)
        {
            if (address == null) return null;
            if (address.IsIPv4MappedToIPv6) address = address.MapToIPv4();
            return address.ToString();
        }
    }

    /// <summary>
    /// 传输错误诊断端口（可选能力，M3-6b 解耦用）：实现方在协议/载荷层发现错误时上报一行文本。
    /// </summary>
    public interface IClientTransportErrorSource
    {
        /// <summary>错误文本（诊断面消费：会话语义仍由相位机承担）。</summary>
        event Action<string> OnError;
    }

    /// <summary>
    /// 客户端传输窄端口（《状态同步实施方案》§4.6 可替换性的**客户端侧**）： `RoomClient` 只依赖这几个操作与 3 个事件，不感知 kcp2k——换传输实现、或写假件做单测零改动。
    /// </summary>
    public interface IClientTransport : IDisposable
    {
        bool Connected { get; }

        void Connect(string address, int port);
        void Disconnect();
        void TickIncoming();
        void TickOutgoing();

        /// <summary>发送一段已编码载荷（实现须**同步拷贝**，调用方随后可复用缓冲）。</summary>
        void Send(ArraySegment<byte> data, bool reliable);

        event Action OnConnected;

        /// <summary>载荷、是否来自可靠通道。</summary>
        event Action<ArraySegment<byte>, bool> OnData;
        event Action OnDisconnected;
    }

    /// <summary>
    /// 房间传输窄端口（《状态同步实施方案》§4.6 可替换性）： FrameAggregator / AuthSim / SnapshotDiffer 等房间业务组件只依赖这 3 类操作 + 连接元数据 + 3 个事件。
    /// </summary>
    public interface IRoomTransport : IDisposable
    {
        /// <summary>
        /// 绑定并启动监听。
        /// </summary>
        void Start(int port);

        /// <summary>
        /// 实际绑定的端口（<see cref="Start"/> 之后有效；未启动/假件返回 -1）。
        /// 与 <c>Start(0)</c> 配合即"系统分配 + 回读"，调用方据此连接。
        /// </summary>
        int BoundPort { get; }

        void TickIncoming();
        void TickOutgoing();

        void SendTo(int connectionId, ArraySegment<byte> data, bool reliable);
        void Broadcast(ArraySegment<byte> data, bool reliable);
        void Disconnect(int connectionId);

        /// <summary>
        /// 规范化远端地址（**无端口**；IPv4 点分 / IPv6 压缩小写，IPv4-mapped 归一为 IPv4—— 规则见 <see cref="RemoteAddress"/>）。
        /// </summary>
        string GetRemoteAddress(int connectionId);

        /// <summary>connectionId、载荷、是否来自可靠通道。</summary>
        event Action<int, ArraySegment<byte>, bool> OnData;
        event Action<int> OnConnected;
        event Action<int> OnDisconnected;
    }
}
