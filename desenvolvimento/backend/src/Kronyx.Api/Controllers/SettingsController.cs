using Kronyx.Application.Settings;
using Kronyx.Domain.Settings;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Kronyx.Api.Controllers;

[ApiController]
[Authorize]
[Route("api/settings")]
public class SettingsController(ISettingsService service) : ControllerBase
{
    /// <summary>Dados da tela de login (nome, tipo de login, fundo e provedores ativos).</summary>
    [HttpGet("public")]
    [AllowAnonymous]
    public async Task<ActionResult<PublicSettingsResponse>> GetPublic(CancellationToken ct)
        => Ok(await service.GetPublicAsync(ct));

    [HttpGet]
    public async Task<ActionResult<SettingsResponse>> Get(CancellationToken ct)
        => Ok(await service.GetAsync(ct));

    [HttpPut("general")]
    public async Task<ActionResult<GeneralSettingsResponse>> UpdateGeneral(GeneralSettingsRequest request, CancellationToken ct)
        => Ok(await service.UpdateGeneralAsync(request, ct));

    [HttpPut("login")]
    public async Task<ActionResult<LoginSettingsResponse>> UpdateLogin(LoginSettingsRequest request, CancellationToken ct)
        => Ok(await service.UpdateLoginAsync(request, ct));

    [HttpPut("login/security")]
    public async Task<ActionResult<SecuritySettingsResponse>> UpdateSecurity(SecuritySettingsRequest request, CancellationToken ct)
        => Ok(await service.UpdateSecurityAsync(request, ct));

    [HttpPost("login/sso-providers")]
    public async Task<ActionResult<SsoProviderResponse>> CreateProvider(SsoProviderData request, CancellationToken ct)
    {
        var created = await service.CreateProviderAsync(request, ct);
        return Created($"api/settings/login/sso-providers/{created.Id}", created);
    }

    [HttpPut("login/sso-providers/{id:guid}")]
    public async Task<ActionResult<SsoProviderResponse>> UpdateProvider(Guid id, SsoProviderData request, CancellationToken ct)
        => Ok(await service.UpdateProviderAsync(id, request, ct));

    [HttpDelete("login/sso-providers/{id:guid}")]
    public async Task<IActionResult> DeleteProvider(Guid id, CancellationToken ct)
    {
        await service.DeleteProviderAsync(id, ct);
        return NoContent();
    }
}
