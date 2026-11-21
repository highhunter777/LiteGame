using System;
using LiteNet.Quality;
using LiteSync.Client;
using LiteSim.Input;
using LiteSync.Client.Session;
using LiteSync.Protocol.Proto;



namespace LiteGame.Battle.Session.Network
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
        event Action<StateSnapshot> SnapshotReceived;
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
}
