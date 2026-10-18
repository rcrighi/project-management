using Kronyx.Application.Projects;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Kronyx.Api.Controllers;

[ApiController]
[Authorize]
[Route("api")]
public class ProjectsController(IProjectService service) : ControllerBase
{
    [HttpGet("projects")]
    public async Task<ActionResult<PagedResponse<ProjectResponse>>> List(
        [FromQuery] string? search, [FromQuery] Guid? groupId, [FromQuery] int page = 1, [FromQuery] int pageSize = 10, CancellationToken ct = default)
        => Ok(await service.ListAsync(search, groupId, page, pageSize, ct));

    [HttpGet("projects/{id:guid}")]
    public async Task<ActionResult<ProjectResponse>> Get(Guid id, CancellationToken ct)
        => Ok(await service.GetAsync(id, ct));

    [HttpPost("projects")]
    public async Task<ActionResult<ProjectResponse>> Create(ProjectRequest request, CancellationToken ct)
    {
        var created = await service.CreateAsync(request, ct);
        return CreatedAtAction(nameof(Get), new { id = created.Id }, created);
    }

    [HttpPut("projects/{id:guid}")]
    public async Task<ActionResult<ProjectResponse>> Update(Guid id, ProjectRequest request, CancellationToken ct)
        => Ok(await service.UpdateAsync(id, request, ct));

    [HttpPost("projects/{id:guid}/duplicate")]
    public async Task<ActionResult<ProjectResponse>> Duplicate(Guid id, DuplicateProjectRequest request, CancellationToken ct)
    {
        var created = await service.DuplicateAsync(id, request, ct);
        return CreatedAtAction(nameof(Get), new { id = created.Id }, created);
    }

    [HttpPut("projects/{id:guid}/group")]
    public async Task<ActionResult<ProjectResponse>> Move(Guid id, MoveProjectRequest request, CancellationToken ct)
        => Ok(await service.MoveAsync(id, request, ct));

    [HttpDelete("projects/{id:guid}")]
    public async Task<IActionResult> Delete(Guid id, CancellationToken ct)
    {
        await service.DeleteAsync(id, ct);
        return NoContent();
    }

    [HttpGet("project-groups")]
    public async Task<ActionResult<IReadOnlyList<ProjectGroupResponse>>> ListGroups(CancellationToken ct)
        => Ok(await service.ListGroupsAsync(ct));

    [HttpDelete("project-groups/{id:guid}")]
    public async Task<IActionResult> DeleteGroup(Guid id, CancellationToken ct)
    {
        await service.DeleteGroupAsync(id, ct);
        return NoContent();
    }

    [HttpPost("project-groups")]
    public async Task<ActionResult<ProjectGroupResponse>> CreateGroup(ProjectGroupRequest request, CancellationToken ct)
        => Created("api/project-groups", await service.CreateGroupAsync(request, ct));
}
