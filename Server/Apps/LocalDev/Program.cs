using System;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Server.Apps.Meta;
using Server.Features.Actor;
using Server.Features.Logging;

namespace Server.Apps.LocalDev;

internal static class Program
{
    private static async System.Threading.Tasks.Task<int> Main(string[] args)
    {
        try
        {
            await using var meta = MetaHost.Build(Array.Empty<string>());
            var localActors = meta.Services.GetRequiredService<ActorRouter>();
            MetaHost.WireGracefulShutdown(meta);

            await meta.StartAsync();
            try
            {
                var lifetime = meta.Services.GetRequiredService<IHostApplicationLifetime>();
                GameRoom.Program.Run(args, localActors, lifetime.ApplicationStopping);
            }
            finally
            {
                await meta.StopAsync();
            }
            return 0;
        }
        catch (Exception ex)
        {
            HostLog.Error("Boot", "[LocalDev] " + ex);
            return 1;
        }
    }
}
