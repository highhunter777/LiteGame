using System;
using LiteFramework.Core.Serialization;
using LiteProtocol.MetaWire.Core;

namespace LiteGame.Business.Account.Login.Logic.Contracts
{
    /// <summary>失败载荷（Kind + 状态码 + 稳定错误码 + 诊断明细；不含敏感原文）。</summary>
    public sealed class MetaFailure
    {
        public MetaFailureKind Kind;
        public long HttpStatus;
        public string Code;
        public string Detail;

        /// <summary>
        /// 是否"凭证失效"（401 / `auth.unauthorized`）：恢复链据此走**账号重入**（回登录页），
        /// 而不是普通重试或继续用旧令牌（旧令牌重放只会继续 401）。
        /// </summary>
        public bool IsAuthLost => Kind == MetaFailureKind.Rejected
            && (HttpStatus == MetaErrorCodes.HttpUnauthorized
                || string.Equals(Code, MetaErrorCodes.Unauthorized, StringComparison.Ordinal));

        /// <summary>页面与诊断共用的稳定失败标识。</summary>
        public string Reason => Kind == MetaFailureKind.Network ? "Network"
            : Kind == MetaFailureKind.InvalidResponse ? "InvalidResponse"
            : string.IsNullOrEmpty(Code) ? "HTTP" + HttpStatus : Code;

        public static string GetReason(MetaFailure failure) => failure == null ? "Internal" : failure.Reason;

        internal static MetaFailure ParseResponse(IJsonCodec codec, long httpStatus, string body)
            => codec.TryDeserialize<MetaError>(body, out MetaError error) && !string.IsNullOrEmpty(error.Code)
                ? Rejected(httpStatus, error.Code, error.MessageKey)
                : Rejected(httpStatus, "", "");

        public static MetaFailure Network(string detail)
            => new MetaFailure { Kind = MetaFailureKind.Network, HttpStatus = 0, Detail = detail ?? "" };

        public static MetaFailure Rejected(long httpStatus, string code, string detail)
            => new MetaFailure
            {
                Kind = MetaFailureKind.Rejected,
                HttpStatus = httpStatus,
                Code = code ?? "",
                Detail = detail ?? "",
            };

        public static MetaFailure Invalid(string detail)
            => new MetaFailure { Kind = MetaFailureKind.InvalidResponse, HttpStatus = 0, Detail = detail ?? "" };
    }
}
