using Microsoft.AspNetCore.Mvc;
using ScratchBoard.Managers;
using ScratchBoard.Utilities.Contracts;

namespace ScratchBoard.Api.Controllers;

[ApiController]
[Route("health")]
[Produces("application/json")]
public sealed class HealthController(IHealthManager healthManager) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<HealthStatusDto>> Get(CancellationToken cancellationToken)
    {
        var status = await healthManager.CheckHealthAsync(cancellationToken).ConfigureAwait(false);
        return string.Equals(status.Status, "Healthy", StringComparison.Ordinal)
            ? Ok(status)
            : StatusCode(StatusCodes.Status503ServiceUnavailable, status);
    }
}
