using Kronyx.Application.Impacts;
using Kronyx.Application.Schedules;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Kronyx.Api.Controllers;

[ApiController]
[Authorize]
[Route("api/projects/{projectId:guid}")]
public class ImpactsController(IImpactService service) : ControllerBase
{
    [HttpPost("schedule/tasks/{taskId:guid}/impacts")]
    public async Task<ActionResult<ScheduleResponse>> Add(Guid projectId, Guid taskId, ImpactRequest request, CancellationToken ct)
        => Ok(await service.AddAsync(projectId, taskId, request, User.FindFirst("login")?.Value ?? "sistema", ct));

    [HttpPut("impacts/{impactId:guid}")]
    public async Task<ActionResult<ScheduleResponse>> Update(Guid projectId, Guid impactId, UpdateImpactRequest request, CancellationToken ct)
        => Ok(await service.UpdateAsync(projectId, impactId, request, ct));

    [HttpDelete("impacts/{impactId:guid}")]
    public async Task<ActionResult<ScheduleResponse>> Delete(Guid projectId, Guid impactId, CancellationToken ct)
        => Ok(await service.DeleteAsync(projectId, impactId, ct));

    [HttpGet("impact-reasons")]
    public async Task<ActionResult<IReadOnlyList<ImpactReasonResponse>>> ListReasons(Guid projectId, CancellationToken ct)
        => Ok(await service.ListReasonsAsync(projectId, ct));

    [HttpPost("impact-reasons")]
    public async Task<ActionResult<IReadOnlyList<ImpactReasonResponse>>> AddReason(Guid projectId, ImpactReasonRequest request, CancellationToken ct)
        => StatusCode(StatusCodes.Status201Created, await service.AddReasonAsync(projectId, request, ct));

    [HttpPut("impact-reasons/{reasonId:guid}")]
    public async Task<ActionResult<IReadOnlyList<ImpactReasonResponse>>> UpdateReason(Guid projectId, Guid reasonId, ImpactReasonRequest request, CancellationToken ct)
        => Ok(await service.UpdateReasonAsync(projectId, reasonId, request, ct));

    [HttpDelete("impact-reasons/{reasonId:guid}")]
    public async Task<ActionResult<IReadOnlyList<ImpactReasonResponse>>> DeleteReason(Guid projectId, Guid reasonId, CancellationToken ct)
        => Ok(await service.DeleteReasonAsync(projectId, reasonId, ct));
}
