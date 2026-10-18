using Kronyx.Application.Boards;
using Kronyx.Application.Schedules;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Kronyx.Api.Controllers;

[ApiController]
[Authorize]
[Route("api/projects/{projectId:guid}/schedule")]
public class ScheduleController(IScheduleService service, IBoardService board, IProgressService progress) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<ScheduleResponse>> Get(Guid projectId, CancellationToken ct)
        => Ok(await service.GetAsync(projectId, ct));

    [HttpPost("tasks")]
    public async Task<ActionResult<ScheduleResponse>> AddTask(Guid projectId, AddTaskRequest request, CancellationToken ct)
        => Ok(await service.AddTaskAsync(projectId, request, ct));

    [HttpPut("tasks/{taskId:guid}")]
    public async Task<ActionResult<ScheduleResponse>> UpdateTask(Guid projectId, Guid taskId, UpdateTaskRequest request, CancellationToken ct)
        => Ok(await service.UpdateTaskAsync(projectId, taskId, request, ct));

    [HttpDelete("tasks/{taskId:guid}")]
    public async Task<ActionResult<ScheduleResponse>> DeleteTask(Guid projectId, Guid taskId, CancellationToken ct)
        => Ok(await service.DeleteTaskAsync(projectId, taskId, ct));

    [HttpPost("tasks/{taskId:guid}/duplicate")]
    public async Task<ActionResult<ScheduleResponse>> Duplicate(Guid projectId, Guid taskId, DuplicateTaskRequest request, CancellationToken ct)
        => Ok(await service.DuplicateTaskAsync(projectId, taskId, request, ct));

    [HttpPost("tasks/{taskId:guid}/indent")]
    public async Task<ActionResult<ScheduleResponse>> Indent(Guid projectId, Guid taskId, CancellationToken ct)
        => Ok(await service.IndentAsync(projectId, taskId, ct));

    [HttpPost("tasks/{taskId:guid}/outdent")]
    public async Task<ActionResult<ScheduleResponse>> Outdent(Guid projectId, Guid taskId, CancellationToken ct)
        => Ok(await service.OutdentAsync(projectId, taskId, ct));

    [HttpPut("tasks/{taskId:guid}/status")]
    public async Task<ActionResult<ScheduleResponse>> SetStatus(Guid projectId, Guid taskId, SetStatusRequest request, CancellationToken ct)
        => Ok(await service.SetStatusAsync(projectId, taskId, request, ct));

    [HttpPost("tasks/{taskId:guid}/move")]
    public async Task<ActionResult<ScheduleResponse>> Move(Guid projectId, Guid taskId, MoveTaskRequest request, CancellationToken ct)
        => Ok(await service.MoveAsync(projectId, taskId, request, ct));

    /// <summary>Salva as datas atuais do cronograma como baseline (substitui a anterior).</summary>
    [HttpPost("baseline")]
    public async Task<ActionResult<ScheduleResponse>> SaveBaseline(Guid projectId, CancellationToken ct)
        => Ok(await service.SaveBaselineAsync(projectId, ct));

    [HttpDelete("baseline")]
    public async Task<ActionResult<ScheduleResponse>> ClearBaseline(Guid projectId, CancellationToken ct)
        => Ok(await service.ClearBaselineAsync(projectId, ct));

    /// <summary>Configura as colunas do board do projeto (ver <see cref="ConfigureBoardRequest"/>).</summary>
    [HttpPut("/api/projects/{projectId:guid}/board/columns")]
    public async Task<ActionResult<ScheduleResponse>> ConfigureBoard(Guid projectId, ConfigureBoardRequest request, CancellationToken ct)
        => Ok(await board.ConfigureAsync(projectId, request, ct));

    /// <summary>Histórico diário do andamento, usado no gráfico de evolução do Dashboard.</summary>
    [HttpGet("/api/projects/{projectId:guid}/dashboard/history")]
    public async Task<ActionResult<IReadOnlyList<ProgressPointResponse>>> History(Guid projectId, CancellationToken ct)
        => Ok(await progress.HistoryAsync(projectId, ct));
}
