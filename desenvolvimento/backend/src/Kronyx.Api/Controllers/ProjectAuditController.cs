using Kronyx.Application.Audit;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Kronyx.Api.Controllers;

[ApiController]
[Authorize]
[Route("api/projects/{projectId:guid}/history")]
public class ProjectAuditController(IAuditService service) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<AuditEntryResponse>>> History(Guid projectId, [FromQuery] int take = 500, CancellationToken ct = default)
        => Ok(await service.ProjectHistoryAsync(projectId, take, ct));
}
