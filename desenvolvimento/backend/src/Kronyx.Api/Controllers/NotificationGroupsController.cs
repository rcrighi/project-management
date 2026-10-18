using Kronyx.Application.Notifications;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Kronyx.Api.Controllers;

/// <summary>Grupos de signatários do projeto: quem recebe e-mail de quais alterações.</summary>
[ApiController]
[Authorize]
[Route("api/projects/{projectId:guid}/notifications")]
public class NotificationGroupsController(INotificationGroupService service) : ControllerBase
{
    [HttpGet("groups")]
    public async Task<ActionResult<NotificationGroupsResponse>> List(Guid projectId, CancellationToken ct)
        => Ok(await service.ListAsync(projectId, ct));

    [HttpPost("groups")]
    public async Task<ActionResult<NotificationGroupResponse>> Create(Guid projectId, NotificationGroupRequest request, CancellationToken ct)
        => StatusCode(StatusCodes.Status201Created, await service.CreateAsync(projectId, request, ct));

    [HttpPut("groups/{id:guid}")]
    public async Task<ActionResult<NotificationGroupResponse>> Update(Guid projectId, Guid id, NotificationGroupRequest request, CancellationToken ct)
        => Ok(await service.UpdateAsync(projectId, id, request, ct));

    [HttpDelete("groups/{id:guid}")]
    public async Task<IActionResult> Delete(Guid projectId, Guid id, CancellationToken ct)
    {
        await service.DeleteAsync(projectId, id, ct);
        return NoContent();
    }

    /// <summary>Envia agora um e-mail de teste a todos os signatários do grupo.</summary>
    [HttpPost("groups/{id:guid}/test")]
    public async Task<ActionResult<GroupTestResponse>> Test(Guid projectId, Guid id, CancellationToken ct)
        => Ok(await service.SendTestAsync(projectId, id, ct));

    /// <summary>Últimos disparos de notificação do projeto.</summary>
    [HttpGet("log")]
    public async Task<ActionResult<IReadOnlyList<NotificationLogResponse>>> Log(Guid projectId, CancellationToken ct)
        => Ok(await service.ListLogAsync(projectId, ct));
}
