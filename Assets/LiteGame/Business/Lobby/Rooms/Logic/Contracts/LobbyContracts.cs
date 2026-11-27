using LiteGame.Business.Account.Login.Logic.Contracts;
using System.Collections.Generic;
using System.Threading;
using Cysharp.Threading.Tasks;
using LiteProtocol.MetaWire;
using LiteProtocol.MetaWire.Join;
using LiteProtocol.MetaWire.Lobby;
using LiteProtocol.MetaWire.Match;

namespace LiteGame.Business.Lobby.Rooms.Logic.Contracts
{
    /// <summary>大厅授权端点能力：房间、取票、建房与战绩；不向调用方暴露令牌。</summary>
    public interface ILobbyAccountSession
    {
        string AccountId { get; }
        bool IsLoggedIn { get; }

        UniTask<MetaCall<IReadOnlyList<LobbyInstanceView>>> ListRoomsAsync(CancellationToken ct = default);
        UniTask<MetaCall<JoinTicketInfo>> RequestJoinTicketAsync(string roomId, CancellationToken ct = default);
        UniTask<MetaCall<JoinTicketInfo>> CreateRoomTicketAsync(int mapId = 0, int expectedPlayers = 0,
            CancellationToken ct = default);
        UniTask<MetaCall<JoinTicketInfo>> CreateRoomTicketAsync(int mapId, int expectedPlayers,
            string template, string gmKey, CancellationToken ct = default);
        UniTask<MetaCall<IReadOnlyList<MatchRecordInfo>>> ListRecordsAsync(int limit, CancellationToken ct = default);
        void Logout(string reason);
    }

    /// <summary>
    /// Meta 客户端端口（《上云测试专项设计》§2：HTTPS/JSON 四端点）。
    /// </summary>
    public interface ILobbyMetaClient
    {
        /// <summary>按房间号换 Join Ticket（roomId 空 = 服务端缺省房——快速进入通道；版本不符 409）。</summary>
        UniTask<MetaCall<JoinTicketInfo>> RequestJoinTicketAsync(string accessToken, string roomId,
            string buildHash, CancellationToken ct = default);

        /// <summary>创建房间（服务端出唯一新房号并按号签发进房票据——客户端**不发明房号**；响应形状同
        /// <see cref="JoinTicketInfo"/>；版本不符 409、无容量 503，与进房同码表）。
        /// <paramref name="mapId"/>／<paramref name="expectedPlayers"/>（开房参数）0 = 未指定——
        /// 随票据盖章，房间端建房时按表/内核容量校验（越界拒建房）。</summary>
        UniTask<MetaCall<JoinTicketInfo>> CreateRoomAsync(string accessToken, string buildHash, int mapId = 0,
            int expectedPlayers = 0, string template = null, string gmKey = null, CancellationToken ct = default);

        /// <summary>房间列表（玩家可见投影：实例 + 房间明细——挑 roomId 换票用）。</summary>
        UniTask<MetaCall<IReadOnlyList<LobbyInstanceView>>> ListRoomsAsync(string accessToken,
            CancellationToken ct = default);

        /// <summary>最近战绩（按令牌账号；limit 上限 100，服务端 SettlementMaxQueryLimit 同源）。</summary>
        UniTask<MetaCall<IReadOnlyList<MatchRecordInfo>>> ListRecentMatchesAsync(string accessToken, int limit,
            CancellationToken ct = default);
    }

    /// <summary>
    /// 大厅页面消费能力：房间列表与联机入场。
    /// 异步结果与取消由 UniTask 和 CancellationToken 承接。
    /// </summary>
    public interface ILobbySession
    {
        bool IsConfigured { get; }
        string AccountId { get; }

        UniTask<MetaResult<IReadOnlyList<MetaRoomRow>>> ListRoomsAsync(CancellationToken ct = default);
        UniTask<MetaResult<string>> QuickEnterAsync(CancellationToken ct = default);
        UniTask<MetaResult<string>> CreateRoomAsync(int mapId, int expectedPlayers, CancellationToken ct = default);
        UniTask<MetaResult<string>> EnterRoomAsync(string roomId, CancellationToken ct = default);
    }

    /// <summary>
    /// 纯票据边界（流程域消费）：只提供登录态事实、登出与取票/建房取票，不解析地址、不推进流程、不暴露访问令牌。
    /// </summary>
    public interface IRoomTicketSource
    {
        /// <summary>是否配置了联机入口。</summary>
        bool IsConfigured { get; }

        /// <summary>当前登录账号（null = 未登录）。</summary>
        string AccountId { get; }

        /// <summary>是否已登录（令牌在手）。</summary>
        bool IsLoggedIn { get; }

        /// <summary>清登录态（不落令牌原文）。</summary>
        void Logout(string reason);

        /// <summary>按房间号换票（roomId 空 = 服务端缺省房）。</summary>
        UniTask<MetaCall<JoinTicketInfo>> RequestJoinTicketAsync(string roomId, CancellationToken ct = default);

        /// <summary>按注入的默认模板/口令建房取票。</summary>
        UniTask<MetaCall<JoinTicketInfo>> CreateRoomTicketAsync(int mapId = 0, int expectedPlayers = 0,
            CancellationToken ct = default);

        /// <summary>按云端测试房规则建房并取票。</summary>
        UniTask<MetaCall<JoinTicketInfo>> CreateTestRoomTicketAsync(int mapId, string roomKey,
            CancellationToken ct = default);
    }

    public readonly struct LobbyMapOption
    {
        public LobbyMapOption(int id, string name)
        {
            Id = id;
            Name = name ?? string.Empty;
        }

        public int Id { get; }
        public string Name { get; }
    }

    /// <summary>大厅房间行（页面列表投影）。</summary>
    public sealed class MetaRoomRow
    {
        public readonly string RoomId;
        public readonly int Players;
        public readonly int ExpectedPlayers;
        public readonly int MapId;
        public readonly string MapName;

        public MetaRoomRow(string roomId, int players, int expectedPlayers, int mapId, string mapName)
        {
            RoomId = roomId ?? string.Empty;
            Players = players;
            ExpectedPlayers = expectedPlayers;
            MapId = mapId;
            MapName = mapName ?? string.Empty;
        }
    }
}
