using Microsoft.Extensions.DependencyInjection;

namespace ScratchBoard.Engines;

public static class ServiceCollectionExtensions
{
    public static IServiceCollection AddScratchBoardEngines(this IServiceCollection services)
    {
        services.AddSingleton<IScratchItemRulesEngine, ScratchItemRulesEngine>();
        return services;
    }
}
