using LiteGame.Battle.Session.Online.Logic.Network.Session;
using System;
using LiteProtocol.Proto;

namespace LiteGame.Battle.Session.Online.Logic.Room
{
    /// <summary>战斗会话为候战门面提供的协议事实和发送能力。</summary>
    public interface IRoomSessionFace
    {
        /// <summary>本机是否房主（协议派生态——RoomClient 单源）。</summary>
        bool IsOwner { get; }

        /// <summary>本房期望人数（协议派生态——JoinAck 定值的房事实；0 = 服务器未标注，
        /// 消费方按默认 2 座回落，与 <c>BattleContext</c> 的定容口径同源）。</summary>
        int ExpectedPlayers { get; }

        /// <summary>席位实时面最新快照（协议缓存单源——RoomClient；未收到前为 null）。</summary>
        RoomSeats Seats { get; }

        bool HasStarted { get; }
        bool HasEnded { get; }
        ClientSessionPhase Phase { get; }

        /// <summary>提前开局被拒反馈（成功路径以 OnStartGame 广播为准——本事件只在被拒时到达，RoomClient 契约）。</summary>
        event Action<StartMatchResponse> StartMatchDenied;

        /// <summary>房主迁移通知（载荷＝新房主席位；事实已重算——订阅方拉取 IsOwner 取新值）。</summary>
        event Action<OwnerChanged> OwnerChanged;

        /// <summary>席位实时面广播（全量快照——进房/断线/恢复完成时到达）。</summary>
        event Action<RoomSeats> RoomSeatsChanged;

        event Action<StartGame> StartGameReceived;
        event Action<MatchEnded> MatchEndedReceived;
        event Action<ClientSessionPhase, ClientSessionPhase> PhaseChanged;

        /// <summary>返回 false 表示当前连接不可用，未发出请求。</summary>
        bool TrySendStartMatchRequest();
    }
}
