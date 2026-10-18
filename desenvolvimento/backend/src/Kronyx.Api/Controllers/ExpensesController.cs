using Kronyx.Application.Expenses;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Kronyx.Api.Controllers;

/// <summary>Custos adicionais do projeto (Capex/Opex, fixos/variáveis), somados ao custo estimado pelo cronograma.</summary>
[ApiController]
[Authorize]
[Route("api/projects/{projectId:guid}/expenses")]
public class ExpensesController(IExpenseService service) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<ExpensesResponse>> List(Guid projectId, CancellationToken ct)
        => Ok(await service.ListAsync(projectId, ct));

    [HttpPost]
    public async Task<ActionResult<ExpenseResponse>> Create(Guid projectId, ExpenseRequest request, CancellationToken ct)
        => StatusCode(StatusCodes.Status201Created, await service.CreateAsync(projectId, request, ct));

    [HttpPut("{id:guid}")]
    public async Task<ActionResult<ExpenseResponse>> Update(Guid projectId, Guid id, ExpenseRequest request, CancellationToken ct)
        => Ok(await service.UpdateAsync(projectId, id, request, ct));

    [HttpDelete("{id:guid}")]
    public async Task<IActionResult> Delete(Guid projectId, Guid id, CancellationToken ct)
    {
        await service.DeleteAsync(projectId, id, ct);
        return NoContent();
    }
}
