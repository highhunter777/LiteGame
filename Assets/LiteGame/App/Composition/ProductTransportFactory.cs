using LiteGame.Battle.Session.Local.Logic.Contracts;
using LiteGame.Battle.Session.Online.Logic;
using LiteGame.Battle.Session.Online.Logic.Transport;
using LiteGame.App.Content.Config;
using LiteGame.App.Composition;
using System;
using LiteGame.App.Composition.Development;
using LiteNet.Transport;

using LiteFramework.Hosting.Lifecycle;


namespace LiteGame.App.Composition
{
    /// <summary>
    /// 传输工厂：每局按"部署快照 + 本局规则"产一条传输——**真 UDP（安全信封 + KCP）是唯一形态**，
    /// 开发联机拨手动启动的本机服务端进程，与生产同一条路径。
    /// </summary>
    internal sealed class ProductTransportFactory
    {
        private readonly MetaEntryConfig _deploy;
        private readonly IConfigService _config;
        private readonly Func<bool, MatchTransport> _factory;

        /// <param name="deploy">部署快照（信封密钥来源；缺失回落部署侧 env 注入）。</param>
        /// <param name="dev">开发会话端口（本局规则播种；发布形态 = null）。</param>
        /// <param name="config">表装载面（本局判定数值的表值来源——<see cref="IConfigService.TableCombatValues"/>）。</param>
        internal ProductTransportFactory(MetaEntryConfig deploy, IDevSession dev, IConfigService config)
        {
            _deploy = deploy ?? throw new ArgumentNullException(nameof(deploy));
            _config = config ?? throw new ArgumentNullException(nameof(config));

            Func<MatchTransport> inner = () =>
            {
                global::LiteSim.Match.MatchTestRules rules = MatchRulesSeeder.SeedClient(dev);
                PublishRoomValues(_config);
                return new MatchTransport(CreateTransport(_deploy), rules);
            };
            // 弱网注入装饰器（开发形态）：只包传输本身，本局规则原样带过（开发端口不认识会话域类型）。
            _factory = testRoom =>
            {
                MatchTransport match = inner();
                IDevAssembly devAssembly = DevHooks.Current;
                if (devAssembly == null || match.Transport == null) return match;
                IClientTransport wrapped = devAssembly.WrapTransport(testRoom, match.Transport);
                return ReferenceEquals(wrapped, match.Transport)
                    ? match
                    : new MatchTransport(wrapped, match.Rules);
            };
        }

        public MatchTransport Create(bool testRoom) => _factory(testRoom);

        /// <summary>
        /// 本局判定数值发布（**表值单源**，每会话一次）：服务端进程按同一份 `.bytes` 表建房，
        /// 客户端不做运行时覆写合并——两端判定几何必须逐字段同值，否则开局摘要对不上。
        /// 调参路径＝GM 面板 → <c>SimParamsExporter</c> 落表 → 重生成读码 + 重启服务端进程。
        /// </summary>
        private static void PublishRoomValues(IConfigService config)
            => global::LiteSim.Combat.Config.CombatConfig.Publish(config.TableCombatValues);

        /// <summary>
        /// 传输裁决（唯一形态）：安全信封 + KCP。密钥优先取部署快照，缺失回落部署侧 env 注入。
        /// </summary>
        internal static IClientTransport CreateTransport(MetaEntryConfig deploy = null)
            => new LiteNet.Security.Envelope.SecureEnvelopeClientTransport(
                new LiteNet.Transport.Kcp.KcpTransportClient(),
                string.IsNullOrEmpty(deploy?.EnvelopeKeyBase64)
                    ? LiteNet.Security.Crypto.SecureEnvelopeOptions.FromEnvironment()   // 既有口（部署侧 env 注入）
                    : LiteNet.Security.Crypto.SecureEnvelopeOptions.FromBase64(deploy.EnvelopeKeyBase64));  // -envelope.key 优先
    }
}
