using LiteGame.Battle.Session.Online.Logic.Network.Session;
using System;
using LiteNet.Quality;
using LiteSim.Input;
using LiteProtocol.Proto;
using LiteNet.Transport;

namespace LiteGame.Battle.Session.Online.Logic.Network
{
    /// <summary>对局会话端口：提供入房与同步事实、输入上行和会话生命周期操作。</summary>
    public interface IBattleClient : IDisposable
    {
        /// <summary>会话相位（Idle/Connected/SuspectedLost/Reconnecting/Restoring/Failed）。</summary>
        ClientSessionPhase Phase { get; }

        /// <summary>传输连接是否存活。</summary>
        bool Connected { get; }

        /// <summary>网络质量观测（RTT/丢包——HUD 展示面，不参与判定）。</summary>
        NetworkQuality Quality { get; }

        /// <summary>本机是否房主（开房裁决 + 迁移续批）。</summary>
        bool IsOwner { get; }

        int PlayerId { get; }
        int MapId { get; }
        int ExpectedPlayers { get; }
        RoomSeats Seats { get; }

        bool HasStarted { get; }
        StartGame StartGame { get; }
        MatchEnded MatchResult { get; }
        int SnapshotHz { get; }
        int LastSnapshotFrame { get; }

        event Action<JoinAck> JoinAcknowledged;
        event Action<StartMatchResponse> StartMatchDenied;
        event Action<OwnerChanged> OwnerChanged;
        event Action<RoomSeats> RoomSeatsChanged;
        event Action<StartGame> StartGameReceived;
        event Action<ArraySegment<byte>> SnapshotReceived;
        event Action<CombatEventBatch> CombatEventsReceived;
        event Action<MatchEnded> MatchEndedReceived;
        event Action<ReconnectResponse> ReconnectResponseReceived;
        event Action<ClientSessionPhase, ClientSessionPhase> PhaseChanged;

        /// <summary>上行逐帧输入；viewFrame 为视图实际渲染帧，用于服务端回溯。</summary>
        void SendInput(int frame, in SimInputFrame input, int viewFrame);

        void SendMismatch(int frame);

        /// <summary>应用层完成重连快照恢复后，通知服务端恢复广播。</summary>
        bool CompleteRestore();

        /// <summary>主动离房请求；未入座或已断开时不发送。</summary>
        void SendLeave();

        /// <summary>泵驱动：接收（含重连超时巡检）。</summary>
        void TickIncoming();

        /// <summary>泵驱动：发送。</summary>
        void TickOutgoing();

        /// <summary>房主提前开局请求（相位守卫/被拒反馈/成功广播归实现）。</summary>
        void SendStartMatchRequest();

        /// <summary>发起重连（无票据/相位不符返回 false——Failed 终态唯一出路是重建会话）。</summary>
        bool BeginReconnect();

        /// <summary>主动断开（离场路径）。</summary>
        void Disconnect();
    }

    /// <summary>
    /// 对局客户端工厂端口：会话域把"进房参数 + 已裁决的传输"交给它换回 IBattleClient。
    /// </summary>
    public interface IBattleClientFactory
    {
        /// <param name="host">房服地址。</param>
        /// <param name="port">房服端口。</param>
        /// <param name="roomId">房号（Join 载荷）。</param>
        /// <param name="token">进房票据（Join 载荷）。</param>
        /// <param name="buildHash">两端构建身份（Join 载荷；握手准入判据）。</param>
        /// <param name="transport">已装配的传输；成功返回后由客户端持有并释放，构造失败仍由调用方释放。</param>
        IBattleClient Create(string host, int port, string roomId, string token, string buildHash,
            IClientTransport transport);
    }

    /// <summary>
    /// 对局客户端工厂（Battle 域实现）：**生产代码唯一 `new BattleClient` 处**——会话域只持 IBattleClientFactory 端口，Account 会话装配经它建客户端（A1 解耦）。
    /// </summary>
    public sealed class BattleClientFactory : IBattleClientFactory
    {
        public IBattleClient Create(string host, int port, string roomId, string token, string buildHash,
            IClientTransport transport)
            => new BattleClient(host, port, roomId, token, buildHash, transport);
    }
}
