using LiteGame.Business.Lobby.Rooms.Logic.Contracts;
using LiteGame.Business.Account.Login.Logic.Contracts;
using LiteGame.Business.Account.Login.Logic.Http;
using System;
using System.Collections.Generic;
using System.Text;
using System.Threading;
using Cysharp.Threading.Tasks;
using LiteFramework;
using UnityEngine.Networking;
using LiteProtocol.MetaWire;
using LiteProtocol.MetaWire.Core;
using LiteProtocol.MetaWire.Lobby;
using LiteProtocol.MetaWire.Match;
using LiteFramework.Core.Serialization;

namespace LiteGame.Business.Lobby.Rooms.Logic.Http
{
    /// <summary>
    /// 大厅 HTTP 能力：房间、票据与战绩；传输与错误分类复用 MetaHttpClient。
    /// </summary>
    public sealed class LobbyMetaClient : ILobbyMetaClient
    {
        private readonly MetaHttpClient _http;
        private readonly MetaJson _json;
        private readonly Func<string> _requestIdFactory;

        /// <param name="codec">网络契约 JSON 编解码端口（必填；装配面经容器注入 <see cref="IJsonCodec"/>）。</param>
        /// <param name="requestIdFactory">请求标识工厂（缺省时间戳+随机；注入便于测试对数）。</param>
        public LobbyMetaClient(MetaHttpClient http, IJsonCodec codec,
            Func<string> requestIdFactory = null)
        {
            _http = http ?? throw new ArgumentNullException(nameof(http));
            _json = new MetaJson(codec ?? throw new ArgumentNullException(nameof(codec)));
            _requestIdFactory = requestIdFactory ?? DefaultRequestId;
        }

        public async UniTask<MetaCall<JoinTicketInfo>> RequestJoinTicketAsync(string accessToken, string roomId,
            string buildHash, CancellationToken ct = default)
        {
            string body = _json.BuildJoinTicketRequest(_requestIdFactory(), roomId ?? "", buildHash ?? "");
            return await _http.SendAsync("POST", MetaWireEndpoints.JoinTicket, body, accessToken, _json.ParseJoinTicket, ct);
        }

        public UniTask<MetaCall<JoinTicketInfo>> CreateRoomAsync(string accessToken, string buildHash, int mapId = 0,
            int expectedPlayers = 0, string template = null, string gmKey = null, CancellationToken ct = default)
        {
            string body = _json.BuildCreateRoomRequest(_requestIdFactory(), buildHash ?? "", mapId, expectedPlayers,
                template, gmKey);
            return _http.SendAsync("POST", MetaWireEndpoints.CreateRoom, body, accessToken, _json.ParseJoinTicket, ct);
        }

        public UniTask<MetaCall<IReadOnlyList<LobbyInstanceView>>> ListRoomsAsync(string accessToken,
            CancellationToken ct = default)
            => _http.SendAsync("GET", MetaWireEndpoints.RoomsPublic, null, accessToken, _json.ParseRooms, ct);

        public UniTask<MetaCall<IReadOnlyList<MatchRecordInfo>>> ListRecentMatchesAsync(string accessToken, int limit,
            CancellationToken ct = default)
        {
            string path = limit > 0 ? MetaWireEndpoints.Matches + "?limit=" + limit : MetaWireEndpoints.Matches;
            return _http.SendAsync("GET", path, null, accessToken, _json.ParseMatches, ct);
        }

        /// <summary>缺省请求标识：时间戳基 + 随机后缀（仅请求对数用途，不作身份）。</summary>
        private static string DefaultRequestId()
            => DateTimeOffset.UtcNow.ToUnixTimeMilliseconds().ToString("x")
               + "-" + UnityEngine.Random.Range(0, 1_000_000);
    }

    /// <summary>产品云端测试房模板标识；普通玩家建房不指定模板。</summary>
    public static class RoomTemplates
    {
        public const string TestRoomTemplate = "sandbox";
    }
}
