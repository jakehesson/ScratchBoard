using ScratchBoard.ResourceAccess;
using ScratchBoard.Utilities.Abstractions;
using ScratchBoard.Utilities.Contracts;

namespace ScratchBoard.Managers;

internal sealed class HealthManager(
    IScratchItemAccess itemAccess,
    IClock clock) : IHealthManager
{
    public async Task<HealthStatusDto> CheckHealthAsync(CancellationToken cancellationToken = default)
    {
        var isDatabaseHealthy = await itemAccess
            .CheckHealthAsync(cancellationToken)
            .ConfigureAwait(false);

        var status = isDatabaseHealthy ? "Healthy" : "Unhealthy";
        var checks = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["database"] = status
        };

        return new HealthStatusDto(
            status,
            checks,
            clock.UtcNow.ToUniversalTime());
    }
}
