using System;
using LiteFramework.Services.Content.Loading;

namespace LiteFramework.Hosting.Identity
{
    /// <summary>
    /// 构建身份（BuildIdentity）：一次安装包的稳定身份面。只由组合根构造，
    /// 业务代码不各自拼 buildHash/AppVersion/平台/渠道。
    /// </summary>
    public sealed class BuildIdentity
    {
        /// <summary>联机版本哈希（与 Server 同源；Join/换票/重连版本基准）。</summary>
        public string BuildHash { get; }

        /// <summary>安装包版本（Application.version；诊断与兼容身份串）。</summary>
        public string AppVersion { get; }

        /// <summary>运行平台（Application.platform 的稳定名，如 WindowsPlayer）。</summary>
        public string Platform { get; }

        /// <summary>发布渠道（空 = 未声明；渠道包由部署/构建注入）。</summary>
        public string Channel { get; }

        /// <summary>UI API 版本（单源 = UIApiManifest.ApiVersion）。</summary>
        public int BridgeApiVersion { get; }

        public BuildIdentity(string buildHash, string appVersion, string platform, string channel, int bridgeApiVersion)
        {
            if (string.IsNullOrEmpty(buildHash)) throw new ArgumentException("BuildHash 不得为空", nameof(buildHash));
            if (bridgeApiVersion < 0) throw new ArgumentOutOfRangeException(nameof(bridgeApiVersion));
            BuildHash = buildHash;
            AppVersion = appVersion ?? string.Empty;
            Platform = platform ?? string.Empty;
            Channel = channel ?? string.Empty;
            BridgeApiVersion = bridgeApiVersion;
        }
    }

    /// <summary>
    /// 内容身份（ContentIdentity）：当前已确认内容代次的可诊断身份面。
    /// 由组合根在内容/配置装配后绑定；未绑定 = <see cref="Empty"/>（内置内容）。
    /// </summary>
    public readonly struct ContentIdentity
    {
        public string ReleaseId { get; }
        public ulong Generation { get; }
        public long Revision { get; }
        public uint ConfigDigestBase { get; }
        public string RootMotionDigest { get; }

        public ContentIdentity(string releaseId, ulong generation, long revision,
            uint configDigestBase, string rootMotionDigest)
        {
            ReleaseId = string.IsNullOrEmpty(releaseId) ? ContentGeneration.BuiltinReleaseId : releaseId;
            Generation = generation;
            Revision = revision;
            ConfigDigestBase = configDigestBase;
            RootMotionDigest = rootMotionDigest ?? string.Empty;
        }

        public bool IsBuiltin => string.Equals(ReleaseId, ContentGeneration.BuiltinReleaseId, StringComparison.Ordinal);

        public static ContentIdentity Empty { get; } = new ContentIdentity(
            ContentGeneration.BuiltinReleaseId, 0, 0, 0, string.Empty);

        public override string ToString()
            => ReleaseId + "#" + Generation + " rev=" + Revision + " cfg=" + ConfigDigestBase.ToString("x8");
    }

    /// <summary>现场包身份（BuildHash/AppVersion/Platform）；由 IdentityContext.Diagnostics 投影。</summary>
    public readonly struct DiagnosticIdentity
    {
        public string BuildHash { get; }
        public string AppVersion { get; }
        public string Platform { get; }

        public DiagnosticIdentity(string buildHash, string appVersion, string platform)
        {
            BuildHash = buildHash ?? string.Empty;
            AppVersion = appVersion ?? string.Empty;
            Platform = platform ?? string.Empty;
        }

        public static DiagnosticIdentity Unknown { get; } = new DiagnosticIdentity(string.Empty, string.Empty, string.Empty);

        public bool IsKnown => !string.IsNullOrEmpty(BuildHash);
    }

    /// <summary>握手身份：只暴露 Join/换票需要的稳定字段（不把整个 IdentityContext 带进网络层）。</summary>
    public readonly struct HandshakeIdentity
    {
        public string BuildHash { get; }

        public HandshakeIdentity(string buildHash)
        {
            if (string.IsNullOrEmpty(buildHash)) throw new ArgumentException("BuildHash 不得为空", nameof(buildHash));
            BuildHash = buildHash;
        }
    }

    /// <summary>
    /// 结构身份（SchemaIdentity）：协议/Sim/配置/存档 schema 版本。
    /// 0 = 未声明（当前发布描述未声明该轴；CompatibilityMode.Off 下不参与数值比较）。
    /// </summary>
    public readonly struct SchemaIdentity
    {
        public int ProtocolVersion { get; }
        public int SimVersion { get; }
        public int ConfigSchemaVersion { get; }
        public int SaveSchemaVersion { get; }

        public SchemaIdentity(int protocolVersion, int simVersion, int configSchemaVersion, int saveSchemaVersion)
        {
            ProtocolVersion = protocolVersion;
            SimVersion = simVersion;
            ConfigSchemaVersion = configSchemaVersion;
            SaveSchemaVersion = saveSchemaVersion;
        }
    }
}
