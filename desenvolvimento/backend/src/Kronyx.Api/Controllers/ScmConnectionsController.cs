using Kronyx.Application.SourceControl;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Kronyx.Api.Controllers;

[ApiController]
[Authorize]
[Route("api/settings/repositories/connections")]
public class ScmConnectionsController(IScmConnectionService service) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<ScmConnectionResponse>>> List(CancellationToken ct) => Ok(await service.ListAsync(ct));

    [HttpPost]
    public async Task<ActionResult<ScmConnectionResponse>> Create(ScmConnectionRequest request, CancellationToken ct)
    {
        var created = await service.CreateAsync(request, ct);
        return Created($"api/settings/repositories/connections/{created.Id}", created);
    }

    [HttpPut("{id:guid}")]
    public async Task<ActionResult<ScmConnectionResponse>> Update(Guid id, ScmConnectionRequest request, CancellationToken ct) => Ok(await service.UpdateAsync(id, request, ct));

    [HttpDelete("{id:guid}")]
    public async Task<IActionResult> Delete(Guid id, CancellationToken ct)
    {
        await service.DeleteAsync(id, ct);
        return NoContent();
    }

    /// <summary>Testa a conexão com o serviço usando o token guardado.</summary>
    [HttpPost("{id:guid}/test")]
    public async Task<ActionResult<ScmTestResult>> Test(Guid id, CancellationToken ct) => Ok(await service.TestAsync(id, ct));
}
