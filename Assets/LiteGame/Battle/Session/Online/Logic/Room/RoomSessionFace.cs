using LiteGame.Battle.Session.Online.Logic.Network.Session;
using System;
using LiteProtocol.Proto;
using LiteGame.Battle.Session.Online.Logic.Network;

namespace LiteGame.Battle.Session.Online.Logic.Room
{
    /// <summary>Battle 阶段装订和摘除候战会话的端口。</summary>
    public interface IRoomSessionBridge
    {
        /// <summary>替换旧会话。同一会话重复装订时保留当前绑定。</summary>
        void BindSession(IRoomSessionFace session);

        /// <summary>Battle 阶段收尾时摘除当前会话。</summary>
        void UnbindSession();
    }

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

    /// <summary>从对局客户端投影房间席位、房主与开局操作。</summary>
    public sealed class RoomSessionFace : IRoomSessionFace
    {
        private readonly IBattleClient _battle;

        public RoomSessionFace(IBattleClient battle)
            => _battle = battle ?? throw new ArgumentNullException(nameof(battle));

        public bool IsOwner => _battle.IsOwner;

        public int ExpectedPlayers => _battle.ExpectedPlayers;

        public RoomSeats Seats => _battle.Seats;

        public bool HasStarted => _battle.HasStarted;
        public bool HasEnded => _battle.MatchResult != null;
        public ClientSessionPhase Phase => _battle.Phase;

        public event Action<StartMatchResponse> StartMatchDenied
        {
            add => _battle.StartMatchDenied += value;
            remove => _battle.StartMatchDenied -= value;
        }

        public event Action<OwnerChanged> OwnerChanged
        {
            add => _battle.OwnerChanged += value;
            remove => _battle.OwnerChanged -= value;
        }

        public event Action<RoomSeats> RoomSeatsChanged
        {
            add => _battle.RoomSeatsChanged += value;
            remove => _battle.RoomSeatsChanged -= value;
        }

        public event Action<StartGame> StartGameReceived
        {
            add => _battle.StartGameReceived += value;
            remove => _battle.StartGameReceived -= value;
        }

        public event Action<MatchEnded> MatchEndedReceived
        {
            add => _battle.MatchEndedReceived += value;
            remove => _battle.MatchEndedReceived -= value;
        }

        public event Action<ClientSessionPhase, ClientSessionPhase> PhaseChanged
        {
            add => _battle.PhaseChanged += value;
            remove => _battle.PhaseChanged -= value;
        }

        public bool TrySendStartMatchRequest()
        {
            if (Phase != ClientSessionPhase.Connected || !_battle.Connected) return false;
            _battle.SendStartMatchRequest();
            return true;
        }
    }
}
