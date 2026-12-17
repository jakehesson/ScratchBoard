using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using ScratchBoard.ResourceAccess.Persistence;
using ScratchBoard.Resources;

namespace ScratchBoard.ResourceAccess;

public static class ServiceCollectionExtensions
{
    public static IServiceCollection AddScratchBoardResourceAccess(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        var options = new DatabaseOptions();
        configuration.GetSection(DatabaseOptions.SectionName).Bind(options);

        var connectionString = configuration.GetConnectionString("DefaultConnection");
        if (!string.IsNullOrWhiteSpace(connectionString))
        {
            options.ConnectionString = connectionString;
        }
        else if (string.IsNullOrWhiteSpace(options.ConnectionString))
        {
            options.ConnectionString = DatabaseOptions.DefaultConnectionString;
        }

        services.AddSingleton(options);
        services.AddSingleton<SqlitePragmaInterceptor>();

        services.AddDbContext<ScratchBoardDbContext>((sp, dbOptions) =>
        {
            var dbCfg = sp.GetRequiredService<DatabaseOptions>();
            var interceptor = sp.GetRequiredService<SqlitePragmaInterceptor>();
            dbOptions.UseSqlite(dbCfg.ConnectionString);
            dbOptions.AddInterceptors(interceptor);
        });

        services.AddScoped<IScratchItemAccess, ScratchItemAccess>();
        services.AddScoped<IDatabaseBootstrap, DatabaseBootstrap>();

        return services;
    }
}
