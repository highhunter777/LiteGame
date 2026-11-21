using LiteGame.Battle.Session.Network;
using System;
using LiteSync.Protocol.Proto;

namespace LiteGame.Battle.Session.Room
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

        public void SendStartMatchRequest() => _battle.SendStartMatchRequest();
    }
}