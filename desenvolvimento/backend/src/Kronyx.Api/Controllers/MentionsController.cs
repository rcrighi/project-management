using Kronyx.Application.Mentions;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Kronyx.Api.Controllers;

[ApiController]
[Authorize]
[Route("api")]
public class MentionsController(IMentionService service) : ControllerBase
{
    private string Login => User.FindFirst("login")?.Value ?? "sistema";

    [HttpGet("projects/{projectId:guid}/mentionable")]
    public async Task<ActionResult<IReadOnlyList<MentionableUser>>> Mentionable(Guid projectId, CancellationToken ct)
        => Ok(await service.ListMentionableAsync(projectId, ct));

    [HttpGet("me/notifications")]
    public async Task<ActionResult<UserNotificationsResponse>> Mine(CancellationToken ct)
        => Ok(await service.ListMineAsync(Login, ct));

    [HttpPost("me/notifications/{id:guid}/read")]
    public async Task<ActionResult<UserNotificationsResponse>> Read(Guid id, CancellationToken ct)
        => Ok(await service.MarkReadAsync(Login, id, ct));

    [HttpPost("me/notifications/read-all")]
    public async Task<ActionResult<UserNotificationsResponse>> ReadAll(CancellationToken ct)
        => Ok(await service.MarkAllReadAsync(Login, ct));
}
