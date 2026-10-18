using Kronyx.Application.Ai;
using Kronyx.Application.Common;
using Kronyx.Domain.Ai;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Kronyx.Api.Controllers;

public record LoginCodeRequest(string Code);

/// <summary>Login das assinaturas (CLIs oficiais) conduzido pela interface: link do navegador → código → conectado.</summary>
[ApiController]
[Authorize]
[Route("api/settings/ai/cli")]
public class AiCliLoginController(IAiCliLogin login) : ControllerBase
{
    [HttpPost("{provider}/login")]
    public ActionResult<AiLoginStatus> Start(AiProvider provider) => Ok(login.Start(provider));

    [HttpGet("login/{id:guid}")]
    public ActionResult<AiLoginStatus> Get(Guid id) => login.Get(id) is { } s ? Ok(s) : throw new NotFoundException("Tentativa de login não encontrada ou expirada.");

    [HttpPost("login/{id:guid}/code")]
    public async Task<ActionResult<AiLoginStatus>> Code(Guid id, LoginCodeRequest request) => Ok(await login.SubmitCodeAsync(id, request.Code));

    [HttpDelete("login/{id:guid}")]
    public IActionResult Cancel(Guid id)
    {
        login.Cancel(id);
        return NoContent();
    }

    [HttpPost("{provider}/logout")]
    public async Task<IActionResult> Logout(AiProvider provider, CancellationToken ct)
    {
        await login.LogoutAsync(provider, ct);
        return NoContent();
    }
}
