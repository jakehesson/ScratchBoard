using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using ScratchBoard.Engines;
using ScratchBoard.ResourceAccess;
using ScratchBoard.Utilities.Abstractions;

namespace ScratchBoard.Managers;

public static class ServiceCollectionExtensions
{
    public static IServiceCollection AddScratchBoardManagers(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        services.AddSingleton<IClock, SystemClock>();
        services.AddScratchBoardResourceAccess(configuration);
        services.AddScratchBoardEngines();

        services.AddScoped<IScratchItemManager, ScratchItemManager>();
        services.AddScoped<IHealthManager, HealthManager>();
        services.AddScoped<IDatabaseInitializer, DatabaseInitializer>();

        return services;
    }

    public static async Task InitializeScratchBoardDatabaseAsync(
        this IServiceProvider services,
        CancellationToken cancellationToken = default)
    {
        using var scope = services.CreateScope();
        var initializer = scope.ServiceProvider.GetRequiredService<IDatabaseInitializer>();
        await initializer.InitializeAsync(cancellationToken).ConfigureAwait(false);
    }
}
