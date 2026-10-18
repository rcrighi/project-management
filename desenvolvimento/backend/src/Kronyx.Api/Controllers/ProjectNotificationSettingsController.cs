using Kronyx.Application.Notifications;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Kronyx.Api.Controllers;

[ApiController]
[Authorize]
[Route("api/projects/{projectId:guid}/notification-settings")]
public class ProjectNotificationSettingsController(IProjectNotificationSettingsService service, ITaskUpdateReminderService reminders) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<ProjectNotificationSettingsResponse>> Get(Guid projectId, CancellationToken ct) => Ok(await service.GetAsync(projectId, ct));

    [HttpPut]
    public async Task<ActionResult<ProjectNotificationSettingsResponse>> Save(Guid projectId, ProjectNotificationSettingsRequest request, CancellationToken ct)
        => Ok(await service.SaveAsync(projectId, request, ct));

    /// <summary>Atividades que hoje estão sem atualização de acompanhamento. <c>days</c> simula um limite diferente do salvo.</summary>
    [HttpGet("task-updates")]
    public async Task<ActionResult<TaskUpdateReport>> TaskUpdates(Guid projectId, [FromQuery] int? days, CancellationToken ct) => Ok(await reminders.PreviewAsync(projectId, days, ct));

    /// <summary>Envia agora o lembrete de atividades sem atualização aos grupos do projeto (serve para testar).</summary>
    [HttpPost("task-updates/send")]
    public async Task<ActionResult<TaskUpdateReminderResult>> SendTaskUpdates(Guid projectId, CancellationToken ct) => Ok(await reminders.SendNowAsync(projectId, ct));
}
