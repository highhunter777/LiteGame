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
using LiteProtocol.MetaWire.Join;
using LiteProtocol.MetaWire.Core;
using LiteProtocol.MetaWire.Lobby;
using LiteProtocol.MetaWire.Match;
using LiteProtocol.MetaWire.Matchmaking;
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

        public UniTask<MetaCall<PartyInfo>> CreatePartyAsync(string accessToken, int modeId, CancellationToken ct = default)
        {
            string body = _json.BuildCreatePartyRequest(_requestIdFactory(), modeId);
            return _http.SendAsync("POST", MetaWireEndpoints.PartyCreate, body, accessToken, _json.ParsePartyInfo, ct);
        }

        public UniTask<MetaCall<PartyInfo>> JoinPartyAsync(string accessToken, string partyCode, CancellationToken ct = default)
        {
            string body = _json.BuildJoinPartyRequest(_requestIdFactory(), partyCode);
            return _http.SendAsync("POST", MetaWireEndpoints.PartyJoin, body, accessToken, _json.ParsePartyInfo, ct);
        }

        public UniTask<MetaCall<PartyInfo>> LeavePartyAsync(string accessToken, CancellationToken ct = default)
        {
            string body = _json.BuildLeavePartyRequest(_requestIdFactory());
            return _http.SendAsync("POST", MetaWireEndpoints.PartyLeave, body, accessToken, _json.ParsePartyInfo, ct);
        }

        public UniTask<MetaCall<PartyInfo>> GetPartyAsync(string accessToken, CancellationToken ct = default)
            => _http.SendAsync("GET", MetaWireEndpoints.PartyGet, null, accessToken, _json.ParsePartyInfo, ct);

        public UniTask<MetaCall<MatchTicketStatus>> EnqueueMatchAsync(string accessToken, int modeId, string buildHash,
            string partyId = null, CancellationToken ct = default)
        {
            string body = _json.BuildMatchEnqueueRequest(_requestIdFactory(), modeId, buildHash ?? "", partyId);
            return _http.SendAsync("POST", MetaWireEndpoints.MatchEnqueue, body, accessToken, _json.ParseMatchTicketStatus, ct);
        }

        public UniTask<MetaCall<MatchTicketStatus>> CancelMatchAsync(string accessToken, string ticketId = null,
            CancellationToken ct = default)
        {
            string body = _json.BuildMatchCancelRequest(_requestIdFactory(), ticketId);
            return _http.SendAsync("POST", MetaWireEndpoints.MatchCancel, body, accessToken, _json.ParseMatchTicketStatus, ct);
        }

        public UniTask<MetaCall<MatchTicketStatus>> PollMatchStatusAsync(string accessToken, CancellationToken ct = default)
            => _http.SendAsync("GET", MetaWireEndpoints.MatchPoll, null, accessToken, _json.ParseMatchTicketStatus, ct);

        public UniTask<MetaCall<CustomRoomView>> CreateCustomRoomAsync(string accessToken, string buildHash, int mapId = 0,
            int expectedPlayers = 0, string template = null, string gmKey = null, CancellationToken ct = default)
        {
            string body = _json.BuildCreateRoomRequest(_requestIdFactory(), buildHash ?? "", mapId, expectedPlayers,
                template, gmKey);
            return _http.SendAsync("POST", MetaWireEndpoints.CustomRoomCreate, body, accessToken,
                _json.ParseCustomRoomView, ct);
        }

        public UniTask<MetaCall<CustomRoomView>> JoinCustomRoomAsync(string accessToken, string roomId, string buildHash,
            CancellationToken ct = default)
        {
            string body = _json.BuildCustomRoomJoinRequest(_requestIdFactory(), roomId ?? "", buildHash ?? "");
            return _http.SendAsync("POST", MetaWireEndpoints.CustomRoomJoin, body, accessToken,
                _json.ParseCustomRoomView, ct);
        }

        public UniTask<MetaCall<bool>> LeaveCustomRoomAsync(string accessToken, CancellationToken ct = default)
            => _http.SendAsync("POST", MetaWireEndpoints.CustomRoomLeave, "{}", accessToken,
                _ => MetaCall<bool>.OkResult(true), ct);

        public UniTask<MetaCall<CustomRoomView>> GetCurrentCustomRoomAsync(string accessToken, CancellationToken ct = default)
            => _http.SendAsync("GET", MetaWireEndpoints.CustomRoomCurrent, null, accessToken,
                _json.ParseCustomRoomView, ct);

        public UniTask<MetaCall<CustomRoomView>> StartCustomRoomAsync(string accessToken, string buildHash,
            CancellationToken ct = default)
        {
            string body = _json.BuildCustomRoomStartRequest(_requestIdFactory(), buildHash ?? "");
            return _http.SendAsync("POST", MetaWireEndpoints.CustomRoomStart, body, accessToken,
                _json.ParseCustomRoomView, ct);
        }

        /// <summary>缺省请求标识（线程安全，与 AccountMetaClient 同源，不依赖 Unity 主线程）。</summary>
        private static string DefaultRequestId() => Guid.NewGuid().ToString("N");
    }

    /// <summary>产品云端测试房模板标识；普通玩家建房不指定模板。</summary>
    public static class RoomTemplates
    {
        public const string TestRoomTemplate = "sandbox";
    }
}
