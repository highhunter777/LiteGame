using System.Collections.Generic;
using LiteProtocol.MetaWire.Join;

namespace LiteProtocol.MetaWire.Lobby
{
    /// <summary>建房请求：<c>{ requestId, buildHash, mapId, expectedPlayers, modeId, template, gmKey }</c>。
    /// 客户端不发明房号；0 = 未指定（按服务端默认图/模式/房间模板）。模板非空时口令必须匹配。</summary>
    public sealed class CreateRoomRequest
    {
        public string RequestId { get; set; }
        public string BuildHash { get; set; }
        public int MapId { get; set; }
        public int ExpectedPlayers { get; set; }
        public int ModeId { get; set; }
        public string Template { get; set; }
        public string GmKey { get; set; }
    }

    /// <summary>实例投影（服务端上报事实的投影，不是权威）。</summary>
    public sealed class LobbyInstanceView
    {
        public string InstanceId { get; set; }
        public string BuildHash { get; set; }

        /// <summary>客户端可达地址 <c>host:port</c>。</summary>
        public string Address { get; set; }

        public int MaxRooms { get; set; }
        public int RoomCount { get; set; }
        public int MaxPlayers { get; set; }
        public int PlayerCount { get; set; }
        public bool Draining { get; set; }

        /// <summary>距最近一次心跳的毫秒数（投影新鲜度）。</summary>
        public long LastSeenAgeMs { get; set; }

        /// <summary>房间明细（空/null = 该实例未上报明细——消费方按"无房"处理，不判整表非法）。</summary>
        public List<LobbyRoomEntry> Rooms { get; set; }
    }

    /// <summary>房间明细行（列表投影与实例上报共用同一形状）。</summary>
    public sealed class LobbyRoomEntry
    {
        public string RoomId { get; set; }

        /// <summary>对局阶段（内核 MatchPhase 数值；两端值域同源）。</summary>
        public int Phase { get; set; }

        public int Players { get; set; }

        /// <summary>模板期望人数（0 = 房间未配置）。</summary>
        public int ExpectedPlayers { get; set; }

        /// <summary>地图行键（0 = 未标注）。</summary>
        public int MapId { get; set; }

        /// <summary>玩法模式行键（0 = 未标注）。</summary>
        public int ModeId { get; set; }

        /// <summary>入口类别（0 = CustomRoom）。</summary>
        public int EntryKind { get; set; }
    }

    /// <summary>房间列表响应：<c>{ rooms: [ ... ] }</c>。</summary>
    public sealed class RoomsResponse
    {
        public List<LobbyInstanceView> Rooms { get; set; }
    }

    /// <summary>加入自定义候战房请求。</summary>
    public sealed class CustomRoomJoinRequest
    {
        public string RequestId { get; set; }
        public string RoomId { get; set; }
        public string BuildHash { get; set; }
    }

    /// <summary>房主开局请求。</summary>
    public sealed class CustomRoomStartRequest
    {
        public string RequestId { get; set; }
        public string BuildHash { get; set; }
    }

    /// <summary>自定义候战房席位信息。</summary>
    public sealed class CustomRoomSeatInfo
    {
        public string AccountId { get; set; }
        public bool IsOwner { get; set; }
    }

    /// <summary>自定义候战房视图（Meta 权威）：Status = waiting | starting | none；仅 starting 时下发本账号 JoinTicket。</summary>
    public sealed class CustomRoomView
    {
        public string RoomId { get; set; }
        public string OwnerAccountId { get; set; }
        public int MapId { get; set; }
        public int ExpectedPlayers { get; set; }
        public int ModeId { get; set; }
        public string Status { get; set; }
        public List<CustomRoomSeatInfo> Seats { get; set; }
        public JoinTicketInfo JoinTicket { get; set; }
    }
}
