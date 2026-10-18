using Kronyx.Application.Projects;
using Kronyx.Application.Templates;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Kronyx.Api.Controllers;

[ApiController]
[Authorize]
[Route("api")]
public class ProjectTemplatesController(IProjectTemplateService service) : ControllerBase
{
    [HttpGet("project-templates")]
    public async Task<ActionResult<IReadOnlyList<TemplateResponse>>> List(CancellationToken ct)
        => Ok(await service.ListAsync(ct));

    [HttpPost("projects/{projectId:guid}/template")]
    public async Task<ActionResult<TemplateResponse>> SaveFromProject(Guid projectId, SaveTemplateRequest request, CancellationToken ct)
        => Created("api/project-templates", await service.SaveFromProjectAsync(projectId, request, ct));

    [HttpDelete("project-templates/{id:guid}")]
    public async Task<IActionResult> Delete(Guid id, CancellationToken ct)
    {
        await service.DeleteAsync(id, ct);
        return NoContent();
    }

    [HttpPost("project-templates/{id:guid}/projects")]
    public async Task<ActionResult<ProjectResponse>> CreateProject(Guid id, CreateFromTemplateRequest request, CancellationToken ct)
    {
        var created = await service.CreateProjectAsync(id, request, ct);
        return Created($"api/projects/{created.Id}", created);
    }
}
