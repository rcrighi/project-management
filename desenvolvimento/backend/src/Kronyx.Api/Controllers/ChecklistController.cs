using Kronyx.Application.Checklists;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Kronyx.Api.Controllers;

[ApiController]
[Authorize]
[Route("api/projects/{projectId:guid}")]
public class ChecklistController(IChecklistService service) : ControllerBase
{
    [HttpGet("schedule/tasks/{taskId:guid}/checklist")]
    public async Task<ActionResult<IReadOnlyList<ChecklistItemResponse>>> List(Guid projectId, Guid taskId, CancellationToken ct)
        => Ok(await service.ListAsync(projectId, taskId, ct));

    [HttpPost("schedule/tasks/{taskId:guid}/checklist")]
    public async Task<ActionResult<IReadOnlyList<ChecklistItemResponse>>> Add(Guid projectId, Guid taskId, ChecklistItemRequest request, CancellationToken ct)
        => Ok(await service.AddAsync(projectId, taskId, request, ct));

    [HttpPut("checklist/{itemId:guid}")]
    public async Task<ActionResult<IReadOnlyList<ChecklistItemResponse>>> Update(Guid projectId, Guid itemId, ChecklistItemRequest request, CancellationToken ct)
        => Ok(await service.UpdateAsync(projectId, itemId, request, ct));

    [HttpDelete("checklist/{itemId:guid}")]
    public async Task<ActionResult<IReadOnlyList<ChecklistItemResponse>>> Delete(Guid projectId, Guid itemId, CancellationToken ct)
        => Ok(await service.DeleteAsync(projectId, itemId, ct));
}
