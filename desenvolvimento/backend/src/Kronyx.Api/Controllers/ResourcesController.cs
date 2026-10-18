using Kronyx.Application.Resources;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Kronyx.Api.Controllers;

/// <summary>Recursos pertencem a um projeto: cada projeto tem o seu próprio grupo de recursos.</summary>
[ApiController]
[Authorize]
[Route("api/projects/{projectId:guid}")]
public class ResourcesController(IResourceService service) : ControllerBase
{
    [HttpGet("resources")]
    public async Task<ActionResult<IReadOnlyList<ResourceResponse>>> List(Guid projectId, CancellationToken ct)
        => Ok(await service.ListAsync(projectId, ct));

    [HttpGet("resources/{id:guid}")]
    public async Task<ActionResult<ResourceResponse>> Get(Guid projectId, Guid id, CancellationToken ct)
        => Ok(await service.GetAsync(projectId, id, ct));

    [HttpPost("resources")]
    public async Task<ActionResult<ResourceResponse>> Create(Guid projectId, ResourceRequest request, CancellationToken ct)
    {
        var created = await service.CreateAsync(projectId, request, ct);
        return CreatedAtAction(nameof(Get), new { projectId, id = created.Id }, created);
    }

    [HttpPut("resources/{id:guid}")]
    public async Task<ActionResult<ResourceResponse>> Update(Guid projectId, Guid id, ResourceRequest request, CancellationToken ct)
        => Ok(await service.UpdateAsync(projectId, id, request, ct));

    [HttpDelete("resources/{id:guid}")]
    public async Task<IActionResult> Delete(Guid projectId, Guid id, CancellationToken ct)
    {
        await service.DeleteAsync(projectId, id, ct);
        return NoContent();
    }

    /// <summary>Custo estimado do projeto a partir dos recursos citados nas tarefas.</summary>
    [HttpGet("cost")]
    public async Task<ActionResult<ProjectCostResponse>> Cost(Guid projectId, CancellationToken ct)
        => Ok(await service.GetProjectCostAsync(projectId, ct));
}
