using ScratchBoard.Utilities.Contracts;

namespace ScratchBoard.Managers;

public interface IHealthManager
{
    Task<HealthStatusDto> CheckHealthAsync(CancellationToken cancellationToken = default);
}
