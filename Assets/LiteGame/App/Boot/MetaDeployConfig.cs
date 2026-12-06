using LiteFramework.Adapters.Unity;
using System;
using System.Globalization;

namespace LiteGame.App.Boot
{
    /// <summary>
    /// 联机入口部署配置（《上云测试专项设计》§3 批C："服务器地址/端口与 PSK 可配（构建期注入）"）。
    /// </summary>
    public sealed class MetaEntryConfig
    {
        /// <summary>Meta 基址（末尾不带 /，如 <c>https://meta.example.com</c>）。空 = 未配置。</summary>
        public string MetaUrl = "";

        /// <summary>可选测试邀请码（公网直连封闭测试时经 <c>-meta.invite</c> 烙入 <c>deploy.args</c>）。空 = 不携带。</summary>
        public string InviteCode = "";

        /// <summary>Meta 单请求超时（秒）。</summary>
        public int TimeoutSeconds = 15;

        /// <summary>KCP 安全信封 PSK（Base64，32 字节）。空 = 未注入（回落环境变量口）。</summary>
        public string EnvelopeKeyBase64 = "";

        /// <summary>游客身份键（服务端 `deviceId` 唯一索引：**同值 = 同账号**）。空 = 未注入（回落机器标识）。
        /// 服务端字段上限 128 UTF-8 字节（超限登录被拒）。</summary>
        public string DeviceId = "";

        /// <summary>云端测试房模板名（空 = 走房间服 `default_template`，普通房为 standard）。非空必须同时给
        /// <see cref="RoomGmKey"/>——服务端校验口令，不匹配 403 且房间不创建。</summary>
        public string RoomTemplate = "";

        /// <summary>云端测试房口令（**只经命令行/烙入注入，不入库、不回显**）。
        /// 仅开发者本地配置——测试者包里不带，因此测试者无法建云端测试房。</summary>
        public string RoomGmKey = "";

        /// <summary>内容热更 CDN 基址（空 = 走离线内置包；非空 = YooAsset HostPlayMode）。</summary>
        public string ContentUrl = "";

        /// <summary>可选备用 CDN 基址。</summary>
        public string ContentFallbackUrl = "";

        /// <summary>内容热更请求超时（秒）。</summary>
        public int ContentTimeoutSeconds = 30;

        /// <summary>是否配置了 Meta 基址（联机入口的放行判据——缺配置显性拒绝，不连任何地址）。</summary>
        public bool HasMeta => !string.IsNullOrEmpty(MetaUrl);

        /// <summary>是否配置了内容热更 CDN。</summary>
        public bool HasCdn => !string.IsNullOrEmpty(ContentUrl);
    }

    /// <summary>
    /// 统一部署配置装载（命令行 > StreamingAssets/deploy.args）：同时覆盖 Meta 与内容 CDN 参数。
    /// </summary>
    public static class MetaDeployConfig
    {
        public const string KeyMetaUrl = "meta.url";
        public const string KeyInviteCode = "meta.invite";
        public const string KeyMetaTimeout = "meta.timeout";
        public const string KeyEnvelopeKey = "envelope.key";
        public const string KeyDeviceId = "device.id";
        public const string KeyRoomTemplate = "room.template";
        public const string KeyRoomGmKey = "room.gmkey";
        public const string KeyContentUrl = "content.url";
        public const string KeyContentFallbackUrl = "content.fallback";
        public const string KeyContentTimeout = "content.timeout";

        /// <summary>Unity 入口：读进程命令行（Editor/Player 同源）。</summary>
        public static MetaEntryConfig Load() => Parse(Environment.GetCommandLineArgs());

        /// <summary>Unity 入口（**含包内烙入**）：命令行 &gt; `StreamingAssets/deploy.args` &gt; 默认。
        /// 供宿主之外的消费方（GM 页）取同一份配置——`DeployBake` 是程序集内件，外部不可直读。</summary>
        public static MetaEntryConfig LoadWithBaked()
            => Load(Environment.GetCommandLineArgs(), new DeployBake().ReadArgs());   // 编辑器工具一次性读取（无静态 memo）

        /// <summary>
        /// 三源装载：命令行 > 包内烙入（ = deploy.args 全文）。
        /// </summary>
        public static MetaEntryConfig Load(string[] args, string bakedArgsText)
        {
            string[] baked = Tokenize(bakedArgsText);
            if (baked.Length == 0) return Parse(args);
            if (args == null || args.Length == 0) return Parse(baked);
            var merged = new string[baked.Length + args.Length];
            baked.CopyTo(merged, 0);
            args.CopyTo(merged, baked.Length);
            return Parse(merged);
        }

        /// <summary>烙入文本 → 参数 token 流：按空白切（一行一个 <c>-key=value</c>，与命令行同形）。</summary>
        public static string[] Tokenize(string bakedArgsText)
        {
            if (string.IsNullOrWhiteSpace(bakedArgsText)) return Array.Empty<string>();
            return bakedArgsText.Split(new[] { ' ', '\r', '\n', '\t' }, StringSplitOptions.RemoveEmptyEntries);
        }

        /// <summary>解析参数数组（纯函数；null/空数组 = 全默认）。</summary>
        public static MetaEntryConfig Parse(string[] args)
        {
            var config = new MetaEntryConfig();
            if (args == null) return config;

            for (int i = 0; i < args.Length; i++)
            {
                string arg = args[i];
                if (string.IsNullOrEmpty(arg) || arg[0] != '-') continue;

                // 形态一：-key=value（同 token 内拆）；形态二：-key value（取下一 token）。
                string key = arg.TrimStart('-');
                string value = null;
                int eq = key.IndexOf('=');
                if (eq >= 0)
                {
                    value = key.Substring(eq + 1);
                    key = key.Substring(0, eq);
                }
                else if (i + 1 < args.Length && !args[i + 1].StartsWith("-"))
                {
                    value = args[++i];
                }

                if (string.IsNullOrEmpty(value)) continue;   // 显式空值 = 保持默认

                if (string.Equals(key, KeyMetaUrl, StringComparison.OrdinalIgnoreCase))
                    config.MetaUrl = value.TrimEnd('/');
                else if (string.Equals(key, KeyInviteCode, StringComparison.OrdinalIgnoreCase))
                    config.InviteCode = value.Trim();
                else if (string.Equals(key, KeyMetaTimeout, StringComparison.OrdinalIgnoreCase)
                         && int.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out int seconds)
                         && seconds >= 1)
                    config.TimeoutSeconds = seconds;
                else if (string.Equals(key, KeyEnvelopeKey, StringComparison.OrdinalIgnoreCase))
                    config.EnvelopeKeyBase64 = value.Trim();
                else if (string.Equals(key, KeyDeviceId, StringComparison.OrdinalIgnoreCase))
                    config.DeviceId = value.Trim();
                else if (string.Equals(key, KeyRoomTemplate, StringComparison.OrdinalIgnoreCase))
                    config.RoomTemplate = value.Trim();
                else if (string.Equals(key, KeyRoomGmKey, StringComparison.OrdinalIgnoreCase))
                    config.RoomGmKey = value.Trim();
                else if (string.Equals(key, KeyContentUrl, StringComparison.OrdinalIgnoreCase))
                    config.ContentUrl = value.TrimEnd('/');
                else if (string.Equals(key, KeyContentFallbackUrl, StringComparison.OrdinalIgnoreCase))
                    config.ContentFallbackUrl = value.TrimEnd('/');
                else if (string.Equals(key, KeyContentTimeout, StringComparison.OrdinalIgnoreCase)
                         && int.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out int contentSec)
                         && contentSec >= 1)
                    config.ContentTimeoutSeconds = contentSec;
            }

            return config;
        }
    }
}
