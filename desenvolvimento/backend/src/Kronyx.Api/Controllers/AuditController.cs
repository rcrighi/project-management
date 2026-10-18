using Kronyx.Application.Audit;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Kronyx.Api.Controllers;

[ApiController]
[Authorize]
[Route("api/projects/{projectId:guid}/schedule/tasks/{taskId:guid}/history")]
public class AuditController(IAuditService service) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<AuditEntryResponse>>> History(Guid projectId, Guid taskId, CancellationToken ct)
        => Ok(await service.HistoryAsync(projectId, taskId, ct));
}
