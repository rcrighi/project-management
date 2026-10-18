using Kronyx.Application.Notifications;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Kronyx.Api.Controllers;

/// <summary>Conta de e-mail (SMTP) usada para enviar as notificações do sistema.</summary>
[ApiController]
[Authorize]
[Route("api/settings/notifications")]
public class NotificationSettingsController(INotificationSettingsService service) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<NotificationSettingsResponse>> Get(CancellationToken ct)
        => Ok(await service.GetAsync(ct));

    [HttpPut]
    public async Task<ActionResult<NotificationSettingsResponse>> Update(NotificationSettingsRequest request, CancellationToken ct)
        => Ok(await service.UpdateAsync(request, ct));

    [HttpPost("test")]
    public async Task<ActionResult<TestEmailResponse>> Test(TestEmailRequest request, CancellationToken ct)
        => Ok(await service.SendTestAsync(request, ct));
}
