using Kronyx.Application.Alerts;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Kronyx.Api.Controllers;

[ApiController]
[Authorize]
[Route("api")]
public class AlertsController(IAlertService service) : ControllerBase
{
    /// <summary>Alertas de prazo de todos os projetos (ou só de <c>projectId</c>).</summary>
    [HttpGet("alerts")]
    public async Task<ActionResult<AlertsResponse>> List(
        [FromQuery] Guid? projectId, [FromQuery] int? dueSoonDays, [FromQuery] int? staleDays, CancellationToken ct)
        => Ok(await service.GetAsync(projectId, dueSoonDays, staleDays, ct));
}
