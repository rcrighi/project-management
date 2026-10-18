using Kronyx.Application.Ai;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Kronyx.Api.Controllers;

[ApiController]
[Authorize]
[Route("api/settings/ai/accounts")]
public class AiAccountsController(IAiAccountService service) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<AiAccountResponse>>> List(CancellationToken ct) => Ok(await service.ListAsync(ct));

    [HttpPost]
    public async Task<ActionResult<AiAccountResponse>> Create(AiAccountRequest request, CancellationToken ct)
    {
        var created = await service.CreateAsync(request, ct);
        return Created($"api/settings/ai/accounts/{created.Id}", created);
    }

    [HttpPut("{id:guid}")]
    public async Task<ActionResult<AiAccountResponse>> Update(Guid id, AiAccountRequest request, CancellationToken ct) => Ok(await service.UpdateAsync(id, request, ct));

    [HttpDelete("{id:guid}")]
    public async Task<IActionResult> Delete(Guid id, CancellationToken ct)
    {
        await service.DeleteAsync(id, ct);
        return NoContent();
    }

    /// <summary>Modelos disponíveis para a conta (consultados no provedor, ou sugeridos no caso de assinatura).</summary>
    [HttpGet("{id:guid}/models")]
    public async Task<ActionResult<AiModelsResponse>> Models(Guid id, CancellationToken ct) => Ok(await service.ModelsAsync(id, ct));

    /// <summary>Quais CLIs de IA (modo assinatura) estão instalados no servidor da API.</summary>
    [HttpGet("/api/settings/ai/cli-status")]
    public async Task<ActionResult<IReadOnlyList<AiCliStatus>>> CliStatus(CancellationToken ct) => Ok(await service.CliStatusAsync(ct));

    /// <summary>Testa a conexão com o provedor usando a chave guardada.</summary>
    [HttpPost("{id:guid}/test")]
    public async Task<ActionResult<AiTestResult>> Test(Guid id, CancellationToken ct) => Ok(await service.TestAsync(id, ct));
}
