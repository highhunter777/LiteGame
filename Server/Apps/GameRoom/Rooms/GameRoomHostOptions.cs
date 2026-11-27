using System;
using LiteSim.Combat.Config;
using LiteSim.Map;
using LiteSim.Weapon;
using LiteNet.Transport;
using Server.Features.Room.Hosting;
using Server.Features.Room.Kernel;
using Server.Apps.GameRoom.Monitor;
using Server.Apps.GameRoom.Rooms.Admission;
using Server.Apps.GameRoom.Storage;

namespace Server.Apps.GameRoom.Rooms
{
    /// <summary><see cref="GameRoomHost"/> 构造选项，收敛宿主装配依赖与执行模式开关。</summary>
    public sealed class GameRoomHostOptions
    {
        public RoomConfig Config { get; set; }
        public IJoinTicketValidator TicketValidator { get; set; }
        public string Audience { get; set; }
        public GameRoomConfig GameRoomConfig { get; set; }
        public ISettlementOutbox SettlementOutbox { get; set; }
        public RoomWorkerPool WorkerPool { get; set; }
        public bool MailboxRouting { get; set; }
        public bool DrainMailboxesImmediately { get; set; } = true;
        public RateLimiter RateLimiter { get; set; }
        public bool WorkerExecution { get; set; }
        public CombatConfig? CombatConfig { get; set; }
        public WeaponCatalog Weapons { get; set; }
        public uint GameplayDigestBase { get; set; }
        public Ops Ops { get; set; }
        public JoinAdmissionGate Admission { get; set; }
        public SessionRegistry Sessions { get; set; }
        public ReconnectService Reconnects { get; set; }
        public MapData Map { get; set; }
        public Func<int, MapData> MapCatalog { get; set; }
    }
}
