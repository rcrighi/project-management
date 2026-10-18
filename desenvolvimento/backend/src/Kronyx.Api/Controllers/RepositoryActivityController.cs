using Kronyx.Application.SourceControl;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Kronyx.Api.Controllers;

[ApiController]
[Authorize]
[Route("api/projects/{projectId:guid}/repositories/activity")]
public class RepositoryActivityController(IRepositoryActivityService service) : ControllerBase
{
    /// <summary>Último envio de código de cada repositório do projeto: quando, quem e em qual branch.</summary>
    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<RepositoryActivityResponse>>> Get(Guid projectId, CancellationToken ct) => Ok(await service.GetForProjectAsync(projectId, ct));
}
