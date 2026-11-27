using System;
using System.Collections.Generic;
using System.Globalization;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;
using Server.Features.Logging;

namespace Server.Apps.Meta
{
    /// <summary>Meta 服务宿主入口（《Meta 服务专项设计》§4.1/§4.2/§10）。</summary>
    public static class Program
    {
        public static async Task<int> Main(string[] args)
        {
            try
            {
                Console.OutputEncoding = System.Text.Encoding.UTF8;
            }
            catch (System.IO.IOException)
            {
                var utf8 = new System.Text.UTF8Encoding(false);
                Console.SetOut(new System.IO.StreamWriter(Console.OpenStandardOutput(), utf8) { AutoFlush = true });
                Console.SetError(new System.IO.StreamWriter(Console.OpenStandardError(), utf8) { AutoFlush = true });
            }

            int exitCode = 0;

            // 解析覆盖项（不在此校验——校验由 ValidateOnStart 在启动时统一执行，覆盖文件/环境变量/命令行合并后的最终生效值）。
            var overrides = MetaHost.ParseCliOverrides(args ?? Array.Empty<string>(), out string parseError);
            if (parseError != null)
            {
                HostLog.Error("Boot", "[Server.Apps.Meta] " + parseError);
                return 2;
            }

            WebApplication app = null;
            try
            {
                // 注意：ValidateOnStart 门禁可能在 Build 阶段触发（Host 构造 ConsoleLifetime 时会解析 IOptions<HostOptions>，带出 MetaConfig 校验）。
                app = MetaHost.Build(args, overrides);
                MetaHost.WireGracefulShutdown(app);

                await app.StartAsync();

                MetaConfig effective = app.Services.GetRequiredService<IOptions<MetaConfig>>().Value;
                var server = app.Services.GetRequiredService<IServer>();
                string bound = string.Join(",", server.Features.Get<IServerAddressesFeature>().Addresses);

                HostLog.Info("Boot", string.Format(CultureInfo.InvariantCulture,
                    "[Server.Apps.Meta] 启动：bind={0} maxInbound={1}B shutdown={2}s build={3}",
                    bound, effective.MaxInboundBytes, effective.ShutdownTimeoutSeconds, MetaHost.BuildIdentity));
                HostLog.Info("Boot", "[Server.Apps.Meta] 端点：/live /ready /metrics");
                HostLog.Info("Boot", "[Server.Apps.Meta] 常驻中（Ctrl+C 退出）");

                await app.WaitForShutdownAsync();
            }
            catch (OptionsValidationException ex)
            {
                HostLog.Error("Boot", "[Server.Apps.Meta] 配置非法，拒绝启动：");
                foreach (string failure in ex.Failures)
                    HostLog.Error("Boot", "  - " + failure);
                exitCode = 2;
            }
            catch (Exception ex)
            {
                HostLog.Error("Boot", "[Server.Apps.Meta] 启动失败：" + ex.ToString());
                exitCode = 1;
            }
            finally
            {
                if (app != null)
                {
                    await app.StopAsync();
                    await app.DisposeAsync();
                }
            }

            return exitCode;
        }
    }
}
