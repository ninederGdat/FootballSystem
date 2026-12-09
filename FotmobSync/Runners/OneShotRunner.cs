using FotmobSync.Infrastructure.Resolvers.PositionRole;
using FotmobSync.Services;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace FotmobSync.Runners;

public static class OneShotRunner
{
    public static async Task<int> RunOnceAsync(IServiceProvider services, ILogger logger)
    {
        var resolver = services
            .GetRequiredService<IPositionRoleResolver>();

        try
        {
            await resolver.InitializeAsync();

            using var scope = services.CreateScope();

            var syncRunner = scope.ServiceProvider
                .GetRequiredService<IFotmobSyncRunner>();

            logger.LogInformation(
                "Starting one-shot Fotmob synchronization.");

            await syncRunner.RunAsync();

            logger.LogInformation(
                "One-shot Fotmob synchronization completed successfully.");

            return 0;
        }
        catch (Exception ex)
        {
            logger.LogCritical(
                ex,
                "One-shot Fotmob synchronization failed.");

            return 1;
        }
    }
}