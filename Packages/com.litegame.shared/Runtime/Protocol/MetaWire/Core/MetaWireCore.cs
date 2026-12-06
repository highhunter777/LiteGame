using System.Collections.Generic;
using System.Text;

namespace LiteProtocol.MetaWire.Core
{
    /// <summary>
    /// Meta HTTP 契约的**线形状**（双端唯一真相）：客户端 `LiteGame.App` 编译它。
    /// </summary>
    public sealed class MetaError
    {
        /// <summary>稳定机器可读错误码（客户端按它分支，不解析自由文本）。</summary>
        public string Code { get; set; }

        /// <summary>本地化消息键（客户端按键查表）。</summary>
        public string MessageKey { get; set; }

        /// <summary>非敏感参数（字段名/上限值等；绝不放令牌、字段原文或凭据）。</summary>
        public List<string> Args { get; set; }
    }

    /// <summary>
    /// Meta 端点路径的唯一真相：客户端调用、服务端 `Map*` 挂载、房间服注册客户端都引用这里的常量——
    /// 路径写错从"运行时 404"变成"编译失败"。
    /// </summary>
    public static class MetaWireEndpoints
    {
        /// <summary>游客登录（全服务唯一不带凭据的写面，服务端有按源 IP 的兜底限流）。</summary>
        public const string GuestLogin = "/auth/guest";

        /// <summary>按房间号换 Join Ticket（roomId 空 = 服务端默认房）。</summary>
        public const string JoinTicket = "/lobby/join-ticket";

        /// <summary>创建房间（服务端出唯一新房号并按号签票）。</summary>
        public const string CreateRoom = "/lobby/create-room";

        /// <summary>房间列表（玩家可见投影）。</summary>
        public const string RoomsPublic = "/lobby/rooms/public";

        /// <summary>房间列表（全量，含未公开明细）。</summary>
        public const string RoomsAll = "/lobby/rooms";

        /// <summary>实例注册/心跳（房间服调用，实例密钥鉴权，与结算凭据分权）。</summary>
        public const string InstanceRegister = "/lobby/instances/register";

        /// <summary>结算结果提交（房间服调用，实例密钥）。</summary>
        public const string MatchesResult = "/matches/result";

        /// <summary>按账号查询战绩（玩家令牌）。</summary>
        public const string Matches = "/matches";

        /// <summary>创建匹配小队（玩家令牌）。</summary>
        public const string PartyCreate = "/matchmaking/party/create";

        /// <summary>按小队码加入匹配小队（玩家令牌）。</summary>
        public const string PartyJoin = "/matchmaking/party/join";

        /// <summary>离开当前匹配小队（玩家令牌）。</summary>
        public const string PartyLeave = "/matchmaking/party/leave";

        /// <summary>查询当前所在匹配小队（玩家令牌）。</summary>
        public const string PartyGet = "/matchmaking/party";

        /// <summary>提交匹配票（单人快速匹配或小队整队匹配）。</summary>
        public const string MatchEnqueue = "/matchmaking/enqueue";

        /// <summary>取消排队中的匹配票。</summary>
        public const string MatchCancel = "/matchmaking/cancel";

        /// <summary>轮询当前账号匹配状态与成局票据。</summary>
        public const string MatchPoll = "/matchmaking/status";

        /// <summary>创建自定义候战房（Meta 托管，不连战斗服）。</summary>
        public const string CustomRoomCreate = "/lobby/custom-rooms/create";

        /// <summary>加入自定义候战房（Meta 托管）。</summary>
        public const string CustomRoomJoin = "/lobby/custom-rooms/join";

        /// <summary>离开当前自定义候战房。</summary>
        public const string CustomRoomLeave = "/lobby/custom-rooms/leave";

        /// <summary>查询当前所在自定义候战房状态、席位与开局票据。</summary>
        public const string CustomRoomCurrent = "/lobby/custom-rooms/current";

        /// <summary>房主开局：由 Meta 分配战斗服并为全员签发 JoinTicket。</summary>
        public const string CustomRoomStart = "/lobby/custom-rooms/start";

        /// <summary>查询或保存账号 5 套配枪方案（玩家令牌；PUT 强制 expectedRevision CAS）。</summary>
        public const string Loadouts = "/v1/loadouts";
    }

    /// <summary>
    /// 字段 UTF-8 字节上限（双端唯一真相，按**语义类别**归并而不是按模块）。
    /// 服务端 `FieldLimits` 是本表的别名引用；客户端据此裁剪，避免"注释说同值、代码没裁"。
    /// </summary>
    public static class MetaWireLimits
    {
        /// <summary>短标识：requestId / deviceId / accountId（1..128）。</summary>
        public const int ShortIdBytes = 128;

        /// <summary>业务键：matchId / playerId / instanceId / roomId / buildHash（1..64）。</summary>
        public const int BusinessKeyBytes = 64;

        /// <summary>可达地址 <c>host:port</c>（1..128）。</summary>
        public const int AddressBytes = 128;

        /// <summary>幂等操作标识 operationId（1..256；允许带前缀的复合键）。</summary>
        public const int OperationIdBytes = 256;

        /// <summary>
        /// 按 UTF-8 字节上限裁剪（不拆代理对；超限即截到最后一个完整字符）。
        /// 服务端按字节校验、客户端必须按同一口径裁剪，否则长 deviceId 会被 400 拒绝。
        /// </summary>
        public static string TrimUtf8(string value, int maxBytes)
        {
            if (string.IsNullOrEmpty(value) || maxBytes <= 0) return string.Empty;
            if (Encoding.UTF8.GetByteCount(value) <= maxBytes) return value;

            int bytes = 0;
            for (int i = 0; i < value.Length; i++)
            {
                int size;
                if (char.IsHighSurrogate(value[i]) && i + 1 < value.Length
                    && char.IsLowSurrogate(value[i + 1]))
                {
                    size = 4;
                }
                else if (value[i] < 0x80) size = 1;
                else if (value[i] < 0x800) size = 2;
                else size = 3;

                if (bytes + size > maxBytes) return value.Substring(0, i);
                bytes += size;
                if (size == 4) i++;
            }
            return value;
        }
    }
}
