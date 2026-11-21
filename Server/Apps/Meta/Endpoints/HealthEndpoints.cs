using System.Threading.Tasks;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Server.Apps.Meta.Storage;
using MetaOps = Server.Apps.Meta.Ops.Ops;

namespace Server.Apps.Meta.Endpoints
{
    /// <summary>
    /// 健康检查端点（§11.3）。
    /// </summary>
    internal static class HealthEndpoints
    {
        public static void Map(WebApplication app)
        {
            app.MapGet("/live", () => Results.Text("live", "text/plain"));

            app.MapGet("/ready", async Task<IResult> (HttpContext context, MetaOps ops) =>
            {
                if (ops.Draining)
                {
                    return Results.Text("draining", "text/plain",
                        statusCode: StatusCodes.Status503ServiceUnavailable);
                }

                StorageReadinessProbe probe = context.RequestServices.GetService<StorageReadinessProbe>();
                if (probe != null)
                {
                    MetaConfig meta = context.RequestServices
                        .GetRequiredService<IOptions<MetaConfig>>().Value;
                    if (!await probe.PingAsync(meta.ReadyPingTimeoutMs))
                    {
                        return Results.Text("store-unreachable", "text/plain",
                            statusCode: StatusCodes.Status503ServiceUnavailable);
                    }
                }

                return Results.Text("ready", "text/plain");
            });

            app.MapGet("/metrics", (MetaOps ops) => Results.Text(ops.FormatMetrics(), "text/plain"));
        }
    }
}
