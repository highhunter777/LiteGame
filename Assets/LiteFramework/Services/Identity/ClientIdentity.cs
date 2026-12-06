using System;

namespace LiteFramework.Services.Identity
{
    /// <summary>客户端统一版本身份：承载构建哈希、包版本、平台与当前内容版本号。</summary>
    public sealed class ClientIdentity
    {
        private readonly object _gate = new object();
        private Func<(string PackageVersion, uint ConfigDigestBase, string RootMotionDigest)> _contentProvider;

        public static ClientIdentity Unknown { get; } = new ClientIdentity(string.Empty, string.Empty, string.Empty, allowEmptyBuildHash: true);

        public static ClientIdentity ForDiagnostics(string appVersion, string platform)
            => new ClientIdentity(string.Empty, appVersion, platform, allowEmptyBuildHash: true);

        public string BuildHash { get; }
        public string AppVersion { get; }
        public string Platform { get; }
        public string Channel { get; }
        public bool IsKnown => !string.IsNullOrEmpty(BuildHash);

        public ClientIdentity(string buildHash, string appVersion = "", string platform = "", string channel = "")
            : this(buildHash, appVersion, platform, channel, allowEmptyBuildHash: false)
        {
        }

        private ClientIdentity(string buildHash, string appVersion, string platform, string channel = "", bool allowEmptyBuildHash = false)
        {
            if (!allowEmptyBuildHash && string.IsNullOrEmpty(buildHash))
                throw new ArgumentException("BuildHash 不得为空", nameof(buildHash));

            BuildHash = buildHash ?? string.Empty;
            AppVersion = appVersion ?? string.Empty;
            Platform = platform ?? string.Empty;
            Channel = channel ?? string.Empty;
        }

        public void BindContent(Func<(string PackageVersion, uint ConfigDigestBase, string RootMotionDigest)> provider)
        {
            if (provider == null) throw new ArgumentNullException(nameof(provider));
            lock (_gate)
            {
                if (_contentProvider != null)
                    throw new InvalidOperationException("内容身份已绑定，只允许绑定一次");
                _contentProvider = provider;
            }
        }

        public string FormatContentSummary()
        {
            Func<(string PackageVersion, uint ConfigDigestBase, string RootMotionDigest)> provider;
            lock (_gate) provider = _contentProvider;
            if (provider == null) return "builtin cfg=00000000";
            var c = provider();
            string ver = string.IsNullOrEmpty(c.PackageVersion) ? "builtin" : c.PackageVersion;
            return $"{ver} cfg={c.ConfigDigestBase:x8}";
        }
    }
}
