using LiteGame.Business.Account.Login.Logic.Contracts;
using System;
using System.Collections.Generic;
using LiteFramework;
using LiteProtocol.MetaWire;
using LiteProtocol.MetaWire.Join;
using LiteProtocol.MetaWire.Lobby;
using LiteProtocol.MetaWire.Match;
using LiteProtocol.MetaWire.Matchmaking;
using LiteFramework.Core.Serialization;

namespace LiteGame.Business.Lobby.Rooms.Logic.Http
{
    /// <summary>
    /// Meta 契约编解码单源（请求构造 + 响应解析 + 错误体分类）。
    /// </summary>
    internal sealed class MetaJson
    {
        private readonly IJsonCodec _codec;

        /// <summary>构造（端口注入）：缺省即 fail-fast，解析器不设"静默无实现"形态。</summary>
        internal MetaJson(IJsonCodec codec)
            => _codec = codec ?? throw new ArgumentNullException(nameof(codec));

        // ---- 请求体（形状 = 共享 DTO；字段名 camelCase 由契约设置统一给出）----。

        public string BuildJoinTicketRequest(string requestId, string roomId, string buildHash)
            => _codec.Serialize(new JoinTicketRequest
            {
                RequestId = requestId ?? "",
                RoomId = roomId ?? "",
                BuildHash = buildHash ?? "",
            });

        /// <summary>建房请求：模板为空 = 不携带模板/口令（等价于按服务端默认模板建房）。</summary>
        public string BuildCreateRoomRequest(string requestId, string buildHash, int mapId = 0,
            int expectedPlayers = 0, string template = null, string gmKey = null, int modeId = 0)
        {
            bool hasTemplate = !string.IsNullOrEmpty(template);
            return _codec.Serialize(new CreateRoomRequest
            {
                RequestId = requestId ?? "",
                BuildHash = buildHash ?? "",
                MapId = mapId,
                ExpectedPlayers = expectedPlayers,
                ModeId = modeId,
                Template = hasTemplate ? template : null,
                GmKey = hasTemplate ? (gmKey ?? "") : null,
            });
        }

        public string BuildCreatePartyRequest(string requestId, int modeId)
            => _codec.Serialize(new CreatePartyRequest { RequestId = requestId ?? "", ModeId = modeId });

        public string BuildJoinPartyRequest(string requestId, string partyCode)
            => _codec.Serialize(new JoinPartyRequest { RequestId = requestId ?? "", PartyCode = partyCode ?? "" });

        public string BuildLeavePartyRequest(string requestId)
            => _codec.Serialize(new LeavePartyRequest { RequestId = requestId ?? "" });

        public string BuildMatchEnqueueRequest(string requestId, int modeId, string buildHash, string partyId)
            => _codec.Serialize(new MatchEnqueueRequest
            {
                RequestId = requestId ?? "",
                ModeId = modeId,
                BuildHash = buildHash ?? "",
                PartyId = string.IsNullOrEmpty(partyId) ? null : partyId,
            });

        public string BuildMatchCancelRequest(string requestId, string ticketId)
            => _codec.Serialize(new MatchCancelRequest
            {
                RequestId = requestId ?? "",
                TicketId = string.IsNullOrEmpty(ticketId) ? null : ticketId,
            });

        public string BuildCustomRoomJoinRequest(string requestId, string roomId, string buildHash)
            => _codec.Serialize(new CustomRoomJoinRequest
            {
                RequestId = requestId ?? "",
                RoomId = roomId ?? "",
                BuildHash = buildHash ?? "",
            });

        public string BuildCustomRoomStartRequest(string requestId, string buildHash)
            => _codec.Serialize(new CustomRoomStartRequest
            {
                RequestId = requestId ?? "",
                BuildHash = buildHash ?? "",
            });

        public MetaCall<CustomRoomView> ParseCustomRoomView(string body)
        {
            if (string.IsNullOrWhiteSpace(body))
                return MetaCall<CustomRoomView>.Failed(MetaFailure.Invalid("响应体为空"));
            if (!_codec.TryDeserialize(body, out CustomRoomView value) || value == null)
                return MetaCall<CustomRoomView>.Failed(MetaFailure.Invalid("响应形状不符"));
            if (string.IsNullOrEmpty(value.Status))
                return MetaCall<CustomRoomView>.Failed(MetaFailure.Invalid("缺 status"));
            if (value.Seats == null) value.Seats = new List<CustomRoomSeatInfo>();
            if (string.Equals(value.Status, "starting", StringComparison.Ordinal) && value.JoinTicket != null)
            {
                if (!MetaWireValidator.TryRequire(value.JoinTicket, out string reason))
                    return MetaCall<CustomRoomView>.Failed(MetaFailure.Invalid(reason));
            }
            return MetaCall<CustomRoomView>.OkResult(value);
        }

        public MetaCall<PartyInfo> ParsePartyInfo(string body)
        {
            if (string.IsNullOrWhiteSpace(body) || string.Equals(body.Trim(), "null", StringComparison.Ordinal))
                return MetaCall<PartyInfo>.OkResult(null);
            return _codec.TryDeserialize(body, out PartyInfo value)
                ? MetaCall<PartyInfo>.OkResult(value)
                : MetaCall<PartyInfo>.Failed(MetaFailure.Invalid("响应形状不符"));
        }

        public MetaCall<MatchTicketStatus> ParseMatchTicketStatus(string body)
        {
            if (string.IsNullOrWhiteSpace(body))
                return MetaCall<MatchTicketStatus>.Failed(MetaFailure.Invalid("响应体为空"));
            return _codec.TryDeserialize(body, out MatchTicketStatus value) && value != null
                ? MetaCall<MatchTicketStatus>.OkResult(value)
                : MetaCall<MatchTicketStatus>.Failed(MetaFailure.Invalid("响应形状不符"));
        }

        // ---- 响应体（2xx → 载荷；反序列化失败或必填缺失 = InvalidResponse）----。

        public MetaCall<JoinTicketInfo> ParseJoinTicket(string body)
            => Parse<JoinTicketInfo>(body, MetaWireValidator.TryRequire);

        /// <summary>房间列表：响应是 `{rooms:[...]}` 信封，对外仍是裸列表（既有接口面不变）。
        /// 实例未上报明细（null）归一为空列表——"无房"与"没有该字段"对消费方同义。</summary>
        public MetaCall<IReadOnlyList<LobbyInstanceView>> ParseRooms(string body)
        {
            MetaCall<RoomsResponse> parsed = Parse<RoomsResponse>(body, MetaWireValidator.TryRequire);
            if (!parsed.Ok)
                return MetaCall<IReadOnlyList<LobbyInstanceView>>.Failed(parsed.Failure);

            List<LobbyInstanceView> rooms = parsed.Value.Rooms;
            for (int i = 0; i < rooms.Count; i++)
            {
                if (rooms[i].Rooms == null) rooms[i].Rooms = new List<LobbyRoomEntry>();
            }
            return MetaCall<IReadOnlyList<LobbyInstanceView>>.OkResult(MetaWireCollections.OrEmpty(rooms));
        }

        /// <summary>战绩列表：响应是 `{matches:[...]}` 信封，对外仍是裸列表。</summary>
        public MetaCall<IReadOnlyList<MatchRecordInfo>> ParseMatches(string body)
        {
            MetaCall<MatchesResponse> parsed = Parse<MatchesResponse>(body, MetaWireValidator.TryRequire);
            return parsed.Ok
                ? MetaCall<IReadOnlyList<MatchRecordInfo>>.OkResult(
                    MetaWireCollections.OrEmpty(parsed.Value.Matches))
                : MetaCall<IReadOnlyList<MatchRecordInfo>>.Failed(parsed.Failure);
        }

        /// <summary>通用解析：反序列化 → 必填校验 → 结果包装（失败一律 InvalidResponse）。</summary>
        private MetaCall<T> Parse<T>(string body, MetaWireRequire<T> require) where T : class
        {
            if (string.IsNullOrEmpty(body))
                return MetaCall<T>.Failed(MetaFailure.Invalid("响应体为空"));
            if (!_codec.TryDeserialize(body, out T value))
                return MetaCall<T>.Failed(MetaFailure.Invalid("响应形状不符"));
            if (!require(value, out string reason))
                return MetaCall<T>.Failed(MetaFailure.Invalid(reason));
            return MetaCall<T>.OkResult(value);
        }
    }

    /// <summary>
    /// 响应必填校验（反射反序列化之后的一步）。
    /// </summary>
    internal static class MetaWireValidator
    {
        internal static bool TryRequire(JoinTicketInfo value, out string reason)
        {
            if (value == null) { reason = "响应为空"; return false; }
            if (string.IsNullOrEmpty(value.InstanceId)) { reason = "缺 instanceId"; return false; }
            if (string.IsNullOrEmpty(value.Address)) { reason = "缺 address"; return false; }
            if (string.IsNullOrEmpty(value.RoomId)) { reason = "缺 roomId"; return false; }
            if (string.IsNullOrEmpty(value.Ticket)) { reason = "缺 ticket"; return false; }
            if (value.ExpiresAtMs <= 0) { reason = "缺 expiresAtMs"; return false; }
            reason = null;
            return true;
        }

        internal static bool TryRequire(RoomsResponse value, out string reason)
        {
            if (value == null) { reason = "响应为空"; return false; }
            if (value.Rooms == null) { reason = "缺 rooms 数组"; return false; }
            for (int i = 0; i < value.Rooms.Count; i++)
            {
                LobbyInstanceView instance = value.Rooms[i];
                if (instance == null) { reason = "rooms 元素为空"; return false; }
                if (string.IsNullOrEmpty(instance.InstanceId)) { reason = "实例行缺 instanceId"; return false; }
                if (string.IsNullOrEmpty(instance.Address)) { reason = "实例行缺 address"; return false; }
                if (instance.Rooms == null) continue;      // 未上报明细 = 无房，合法
                for (int r = 0; r < instance.Rooms.Count; r++)
                {
                    LobbyRoomEntry room = instance.Rooms[r];
                    if (room == null) { reason = "房间行为空"; return false; }
                    if (string.IsNullOrEmpty(room.RoomId)) { reason = "房间行缺 roomId"; return false; }
                }
            }
            reason = null;
            return true;
        }

        internal static bool TryRequire(MatchesResponse value, out string reason)
        {
            if (value == null) { reason = "响应为空"; return false; }
            if (value.Matches == null) { reason = "缺 matches 数组"; return false; }
            for (int i = 0; i < value.Matches.Count; i++)
            {
                MatchRecordInfo record = value.Matches[i];
                if (record == null) { reason = "matches 元素为空"; return false; }
                if (string.IsNullOrEmpty(record.MatchId)) { reason = "战绩行缺 matchId"; return false; }
                if (record.FinishedAtMs <= 0) { reason = "战绩行缺 finishedAtMs"; return false; }
            }
            reason = null;
            return true;
        }
    }

    /// <summary>必填校验签名（供 <see cref="MetaJson"/> 的通用解析路径复用）。</summary>
    internal delegate bool MetaWireRequire<in T>(T value, out string reason);

    /// <summary>集合包装：null 归一为空集合（对外仍是 `IReadOnlyList`，既有接口面不变）。</summary>
    internal static class MetaWireCollections
    {
        internal static IReadOnlyList<T> OrEmpty<T>(List<T> items)
            => items == null ? (IReadOnlyList<T>)System.Array.Empty<T>() : items;
    }
}
