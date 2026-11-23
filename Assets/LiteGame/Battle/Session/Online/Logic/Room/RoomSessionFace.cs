using LiteGame.Battle.Session.Online.Logic.Network;
using LiteGame.Battle.Session.Online.Logic.Network.Session;
using System;
using LiteProtocol.Proto;

namespace LiteGame.Battle.Session.Online.Logic.Room
{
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
