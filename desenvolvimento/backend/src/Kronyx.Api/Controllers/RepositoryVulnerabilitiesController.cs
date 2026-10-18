using Kronyx.Application.SourceControl;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Kronyx.Api.Controllers;

[ApiController]
[Authorize]
[Route("api/projects/{projectId:guid}/repositories/vulnerabilities")]
public class RepositoryVulnerabilitiesController(IRepositoryVulnerabilityService service) : ControllerBase
{
    /// <summary>Alertas de segurança em aberto de cada repositório do projeto, por severidade e por origem.</summary>
    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<RepositoryVulnerabilityResponse>>> Get(Guid projectId, CancellationToken ct) => Ok(await service.GetForProjectAsync(projectId, ct));
}
