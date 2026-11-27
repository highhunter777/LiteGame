using System;
using System.Collections.Generic;
using LiteTesting;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Server.Kestrel.Core;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;
using Xunit;
using Server.Apps.Meta;

namespace Server.Apps.Meta.Tests
{
    /// <summary>
    /// 配置范围校验与 Options 装配（《Meta 服务专项设计》§10）。
    /// </summary>
    public sealed class MetaConfigTests
    {
        [Fact]
        [Trait(TestTrait.Category, TestCategory.Contract)]
        public void 非法监听地址_被拒_且一次报全()
        {
            var config = MetaConfig.Default();
            config.BindAddress = "not-a-uri";
            config.MaxInboundBytes = 10;             // 同时越下限
            config.ShutdownTimeoutSeconds = 0;       // 同时越下限

            IReadOnlyList<string> errors = config.Validate();

            // 一次给出全部违规项，而不是逐条反复试错启动
            Assert.Equal(3, errors.Count);
        }

        [Theory]
        [Trait(TestTrait.Category, TestCategory.Contract)]
        [InlineData(1023)]
        [InlineData(0)]
        [InlineData(-1)]
        [InlineData(1024 * 1024 + 1)]
        public void 入站上限越界_被拒(int bytes)
        {
            var config = MetaConfig.Default();
            config.MaxInboundBytes = bytes;
            Assert.NotEmpty(config.Validate());
        }

        // ---- 超时可配 / TLS 门禁 / 连接串脱敏 ----

        [Fact]
        [Trait(TestTrait.Category, TestCategory.Contract)]
        public void 非回环http绑定_默认拒绝_显式豁免后通过()
        {
            var config = MetaConfig.Default();
            config.BindAddress = "http://0.0.0.0:5000";
            Assert.NotEmpty(config.Validate());       // §12"外部接口一律 TLS"门禁化：默认拒绝

            config.AllowNonLoopbackHttp = true;       // 受信内网显式豁免
            Assert.Empty(config.Validate());
        }

        [Fact]
        [Trait(TestTrait.Category, TestCategory.Contract)]
        public void 非回环https绑定_不受http门禁影响()
        {
            var config = MetaConfig.Default();
            config.BindAddress = "https://0.0.0.0:5000";
            Assert.Empty(config.Validate());
        }

        [Fact]
        [Trait(TestTrait.Category, TestCategory.Contract)]
        public void 非法Mongo连接串_错误不回显原串()
        {
            var config = MetaConfig.Default();
            config.MongoConnectionString = "mongodb://user:secret@host:notaport/db";
            config.MongoDatabaseName = "meta";

            IReadOnlyList<string> errors = config.Validate();

            Assert.NotEmpty(errors);
            foreach (string error in errors)
            {
                // 连接串可能含凭据——校验错误必须脱敏（否则泄入 stderr/日志）
                Assert.DoesNotContain("secret", error);
                Assert.DoesNotContain("user:", error);
            }
        }

        [Fact]
        [Trait(TestTrait.Category, TestCategory.Contract)]
        public void Auth密钥长度与编码_非法拒绝_原值不回显()
        {
            var config = MetaConfig.Default();
            config.AuthSigningKeyBase64 = "not-base64";
            Assert.Contains(config.Validate(), error => error.Contains("AuthSigningKeyBase64"));
            Assert.DoesNotContain("not-base64", string.Join(";", config.Validate()));

            config.AuthSigningKeyBase64 = Convert.ToBase64String(new byte[31]);
            Assert.Contains(config.Validate(), error => error.Contains("32 字节"));

            config = MetaConfig.Default();
            config.AuthKeyId = "k.1";
            Assert.Contains(config.Validate(), error => error.Contains("AuthKeyId"));
        }

        [Theory]
        [Trait(TestTrait.Category, TestCategory.Contract)]
        [InlineData(59)]
        [InlineData(604801)]
        public void Auth令牌有效期越界_被拒(int ttl)
        {
            var config = MetaConfig.Default();
            config.AuthTokenTtlSeconds = ttl;
            Assert.Contains(config.Validate(), error => error.Contains("AuthTokenTtlSeconds"));
        }

        [Fact]
        [Trait(TestTrait.Category, TestCategory.Contract)]
        public void 游客登录限流_缺省开启_0为显式关闭_越界被拒()
        {
            Assert.Equal(MetaConfig.DefaultGuestLoginPerMinute, MetaConfig.Default().GuestLoginPerMinute);
            Assert.Empty(MetaConfig.Default().Validate());          // 缺省开启（未鉴权写面的兜底）

            var off = MetaConfig.Default();
            off.GuestLoginPerMinute = 0;                            // 0 = 显式关闭（合法）
            Assert.Empty(off.Validate());

            var bad = MetaConfig.Default();
            bad.GuestLoginPerMinute = -1;
            Assert.Contains(bad.Validate(), error => error.Contains("GuestLoginPerMinute"));

            var huge = MetaConfig.Default();
            huge.GuestLoginPerMinute = 100_001;
            Assert.Contains(huge.Validate(), error => error.Contains("GuestLoginPerMinute"));

            Assert.Equal(MetaConfig.DefaultPlayerRequestsPerMinute, MetaConfig.Default().PlayerRequestsPerMinute);
            var playerOff = MetaConfig.Default();
            playerOff.PlayerRequestsPerMinute = 0;
            Assert.Empty(playerOff.Validate());
            var playerBad = MetaConfig.Default();
            playerBad.PlayerRequestsPerMinute = -1;
            Assert.Contains(playerBad.Validate(), error => error.Contains("PlayerRequestsPerMinute"));
        }

        // ---- Lobby 配置（R3：实例注册 + Join Ticket 签发）----

        private static MetaConfig LobbyReady()
        {
            var config = MetaConfig.Default();
            config.AuthSigningKeyBase64 = Convert.ToBase64String(new byte[32]);
            config.LobbyInstanceKeyBase64 = Convert.ToBase64String(new byte[32]);
            config.LobbyTicketKeyBase64 = Convert.ToBase64String(new byte[32]);
            return config;
        }

        [Fact]
        [Trait(TestTrait.Category, TestCategory.Contract)]
        public void Lobby半段配置_拒绝启动()
        {
            var config = MetaConfig.Default();
            config.LobbyInstanceKeyBase64 = Convert.ToBase64String(new byte[32]);   // 只有一半
            Assert.Contains(config.Validate(), error => error.Contains("LobbyTicketKeyBase64"));

            config = MetaConfig.Default();
            config.LobbyTicketKeyBase64 = Convert.ToBase64String(new byte[32]);
            Assert.Contains(config.Validate(), error => error.Contains("LobbyInstanceKeyBase64"));
        }

        [Fact]
        [Trait(TestTrait.Category, TestCategory.Contract)]
        public void Lobby配置_缺Auth令牌密钥_拒绝启动()
        {
            var config = LobbyReady();
            config.AuthSigningKeyBase64 = "";                   // 签发端点以访问令牌鉴权，缺 Auth 不可用
            Assert.Contains(config.Validate(), error => error.Contains("AuthSigningKeyBase64"));
        }

        [Fact]
        [Trait(TestTrait.Category, TestCategory.Contract)]
        public void Lobby密钥_非法Base64或过短_拒绝_原值不回显()
        {
            var config = LobbyReady();
            config.LobbyInstanceKeyBase64 = "not-base64";
            IReadOnlyList<string> errors = config.Validate();
            Assert.Contains(errors, error => error.Contains("LobbyInstanceKeyBase64"));
            Assert.DoesNotContain("not-base64", string.Join(";", errors));

            config = LobbyReady();
            config.LobbyTicketKeyBase64 = Convert.ToBase64String(new byte[31]);
            Assert.Contains(config.Validate(), error => error.Contains("32 字节"));
        }

        // ---- 结算提交凭据（P1②：与 Lobby 注册分权）----

        [Fact]
        [Trait(TestTrait.Category, TestCategory.Contract)]
        public void 结算凭据_缺省功能关闭_非法即拒绝_原值不回显()
        {
            Assert.Empty(MetaConfig.Default().Validate());       // 空 = 结算端点不提供（与 Lobby 同款"空即关闭"）

            var config = MetaConfig.Default();
            config.SettlementInstanceKeyBase64 = "not-base64";
            IReadOnlyList<string> errors = config.Validate();
            Assert.Contains(errors, error => error.Contains("SettlementInstanceKeyBase64"));
            Assert.DoesNotContain("not-base64", string.Join(";", errors));   // 原值不回显（密钥面统一口径）

            config = MetaConfig.Default();
            config.SettlementInstanceKeyBase64 = Convert.ToBase64String(new byte[31]);   // 可解码但不足 32 字节
            Assert.Contains(config.Validate(), error => error.Contains("32 字节"));
        }

        /// <summary>
        /// P2 批二：结算查询分页边界进配置——缺省值合法；越界或"缺省 &gt; 上限"（不带 limit 的请求必然越界）
        /// 一律拒（§13"任何队列/缓存必须有显式容量"同款）。
        /// </summary>
        [Fact]
        [Trait(TestTrait.Category, TestCategory.Contract)]
        public void 结算查询分页_缺省合法_越界或缺省超上限即拒绝()
        {
            var config = MetaConfig.Default();
            Assert.Equal(MetaConfig.DefaultSettlementQueryLimit, config.SettlementDefaultQueryLimit);
            Assert.Equal(MetaConfig.DefaultSettlementMaxQueryLimit, config.SettlementMaxQueryLimit);
            Assert.Empty(config.Validate());

            config = MetaConfig.Default();
            config.SettlementMaxQueryLimit = 1_001;
            Assert.Contains(config.Validate(), e => e.Contains("SettlementMaxQueryLimit"));

            config = MetaConfig.Default();
            config.SettlementDefaultQueryLimit = 0;
            Assert.Contains(config.Validate(), e => e.Contains("SettlementDefaultQueryLimit"));

            // 缺省 > 上限：不带 limit 的请求必然越界——配置自相矛盾，装载期即拒
            config = MetaConfig.Default();
            config.SettlementDefaultQueryLimit = 50;
            config.SettlementMaxQueryLimit = 10;
            Assert.Contains(config.Validate(), e => e.Contains("不得大于"));
        }

        [Fact]
        [Trait(TestTrait.Category, TestCategory.Contract)]
        public void 结算凭据_与Lobby凭据是两个独立字段_不因Lobby配置而被要求()
        {
            // 分权的事实面：Lobby 配好（含注册凭据）也不代表结算凭据被填——两者互不推导，
            // 结算端点缺凭据时稳定 503（功能关闭），不会"顺手"用 Lobby 凭据顶替。
            var config = LobbyReady();
            Assert.False(string.IsNullOrEmpty(config.LobbyInstanceKeyBase64));
            Assert.True(string.IsNullOrEmpty(config.SettlementInstanceKeyBase64));
            Assert.Empty(config.Validate());
        }

        [Fact]
        [Trait(TestTrait.Category, TestCategory.Contract)]
        public void Lobby票据kid_形状约束_拒绝含分隔符()
        {
            var config = LobbyReady();
            config.LobbyTicketKeyId = "l.1";
            Assert.Contains(config.Validate(), error => error.Contains("LobbyTicketKeyId"));

            config = LobbyReady();
            config.LobbyTicketKeyId = new string('k', 33);
            Assert.Contains(config.Validate(), error => error.Contains("LobbyTicketKeyId"));
        }

        [Fact]
        [Trait(TestTrait.Category, TestCategory.Contract)]
        public void Lobby默认房间号_超字节上限_拒绝()
        {
            var config = LobbyReady();
            config.LobbyDefaultRoomId = new string('c', 65);
            Assert.Contains(config.Validate(), error => error.Contains("LobbyDefaultRoomId"));
        }

        // ---- 以下三项为配置校验的回归钉 ----

        /// <summary>
        /// §5 P0-3"包体在解析前限制长度"：入站上限必须真的落到 Kestrel，而不只是配置对象里的一个数。
        /// </summary>
        [Fact]
        [Trait(TestTrait.Category, TestCategory.Contract)]
        public void 入站上限_落到Kestrel限制()
        {
            var overrides = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
            {
                [MetaHost.ConfigSection + ":MaxInboundBytes"] = "2048",
            };

            WebApplication app = MetaHost.Build(Array.Empty<string>(), overrides);
            try
            {
                KestrelServerOptions kestrel = app.Services.GetRequiredService<IOptions<KestrelServerOptions>>().Value;
                Assert.Equal(2048, kestrel.Limits.MaxRequestBodySize);
            }
            finally
            {
                app.DisposeAsync().AsTask().GetAwaiter().GetResult();
            }
        }

        /// <summary>§10 关闭时限须由配置决定，不得写死默认 30s。</summary>
        [Fact]
        [Trait(TestTrait.Category, TestCategory.Contract)]
        public void 关闭时限_落到HostOptions()
        {
            var overrides = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
            {
                [MetaHost.ConfigSection + ":ShutdownTimeoutSeconds"] = "42",
            };

            WebApplication app = MetaHost.Build(Array.Empty<string>(), overrides);
            try
            {
                HostOptions host = app.Services.GetRequiredService<IOptions<HostOptions>>().Value;
                Assert.Equal(TimeSpan.FromSeconds(42), host.ShutdownTimeout);
            }
            finally
            {
                app.DisposeAsync().AsTask().GetAwaiter().GetResult();
            }
        }
    }
}
