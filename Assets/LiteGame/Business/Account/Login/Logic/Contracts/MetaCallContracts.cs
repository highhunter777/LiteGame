using System;
using LiteFramework.Core.Serialization;
using LiteProtocol.MetaWire.Core;

namespace LiteGame.Business.Account.Login.Logic.Contracts
{
    /// <summary>
    /// Meta 契约的**客户端本地面**（线形状在 MetaWire，双端共用）。
    /// </summary>
    public enum MetaFailureKind
    {
        /// <summary>传输层失败（连不上/DNS/超时/中断）——暂态，可重试。</summary>
        Network = 0,

        /// <summary>服务端拒绝（非 2xx）：Code 携带 meta.* 稳定错误码（如 auth.unauthorized /
        /// lobby.no-capacity / lobby.version-mismatch），HttpStatus 携带状态码；409/401 等确定性，5xx 暂态。</summary>
        Rejected = 1,

        /// <summary>响应形状非法（2xx 但字段缺失/类型不符/坏 JSON）——确定性，重试无效。</summary>
        InvalidResponse = 2,
    }

    /// <summary>稳定错误码的单源（与服务端 <c>AuthErrorCodes</c> 同值；客户端只比对，不发明）。</summary>
    public static class MetaErrorCodes
    {
        /// <summary>访问令牌缺失/失效（服务端 401；恢复链判"账号重入"）。</summary>
        public const string Unauthorized = "auth.unauthorized";

        /// <summary>凭证失效的 HTTP 状态码（与 <see cref="Unauthorized"/> 同判据，两端都收）。</summary>
        public const long HttpUnauthorized = 401;
    }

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

    /// <summary>单次 Meta 调用的结果（Ok=true 时 Value 有效；否则 Failure 有效）。</summary>
    public sealed class MetaCall<T>
    {
        public bool Ok { get; }
        public T Value { get; }
        public MetaFailure Failure { get; }

        private MetaCall(bool ok, T value, MetaFailure failure)
        {
            Ok = ok;
            Value = value;
            Failure = failure;
        }

        public static MetaCall<T> OkResult(T value) => new MetaCall<T>(true, value, null);

        public static MetaCall<T> Failed(MetaFailure failure)
            => new MetaCall<T>(false, default, failure ?? throw new ArgumentNullException(nameof(failure)));
    }

    /// <summary>Meta 调用结果：失败给稳定 reason 文本（消费方据此选文案键，不匹配原文）。</summary>
    public readonly struct MetaResult<T>
    {
        public readonly bool Ok;
        public readonly string Reason;
        public readonly T Value;

        private MetaResult(bool ok, T value, string reason)
        {
            Ok = ok;
            Value = value;
            Reason = reason;
        }

        public static MetaResult<T> Success(T value) => new MetaResult<T>(true, value, null);
        public static MetaResult<T> Fail(string reason) => new MetaResult<T>(false, default, reason ?? "Internal");
    }
}
