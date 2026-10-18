using Kronyx.Application.Ai.Assistant;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Kronyx.Api.Controllers;

[ApiController]
[Authorize]
[Route("api/ai/assistant")]
public class AiAssistantController(IAiAssistantService service) : ControllerBase
{
    /// <summary>Executa uma função do assistente (cronograma, análise de atrasos, insights, ações corretivas…).</summary>
    [HttpPost("run")]
    public async Task<ActionResult<AssistantRunResponse>> Run(AssistantRunRequest request, CancellationToken ct) => Ok(await service.RunAsync(request, ct));

    /// <summary>Aplica ao cronograma um único ajuste que o gerente aprovou na revisão do assistente.</summary>
    [HttpPost("schedule/adjustments/apply")]
    public async Task<ActionResult<ApplyAdjustmentResponse>> ApplyAdjustment(ApplyAdjustmentRequest request, CancellationToken ct) => Ok(await service.ApplyAdjustmentAsync(request, ct));

    /// <summary>Cria no projeto as tarefas de uma proposta de cronograma.</summary>
    [HttpPost("schedule/apply")]
    public async Task<ActionResult<ApplyPlanResponse>> Apply(ApplyPlanRequest request, CancellationToken ct) => Ok(await service.ApplyPlanAsync(request, ct));
}
