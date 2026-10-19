using Kronyx.Application.Attachments;
using Kronyx.Domain.Attachments;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Kronyx.Api.Controllers;

/// <summary>Campos do formulário multipart de envio de anexo.</summary>
public class AttachmentForm
{
    public required IFormFile File { get; init; }
    public AttachmentKind Kind { get; init; } = AttachmentKind.Document;
    public string? Description { get; init; }
}

[ApiController]
[Authorize]
[Route("api/projects/{projectId:guid}")]
public class AttachmentsController(IAttachmentService service) : ControllerBase
{
    /// <summary>Limite do corpo da requisição: o arquivo mais uma folga, para que um arquivo um pouco acima do máximo receba a mensagem clara do domínio.</summary>
    private const long MaxBody = TaskAttachment.MaxFileBytes + 16L * 1024 * 1024;

    [HttpGet("schedule/tasks/{taskId:guid}/attachments")]
    public async Task<ActionResult<IReadOnlyList<AttachmentResponse>>> List(Guid projectId, Guid taskId, CancellationToken ct)
        => Ok(await service.ListAsync(projectId, taskId, ct));

    [HttpPost("schedule/tasks/{taskId:guid}/attachments")]
    [RequestSizeLimit(MaxBody)]
    [RequestFormLimits(MultipartBodyLengthLimit = MaxBody)]
    public async Task<ActionResult<IReadOnlyList<AttachmentResponse>>> Add(Guid projectId, Guid taskId, [FromForm] AttachmentForm form, CancellationToken ct)
    {
        await using var content = form.File.OpenReadStream();
        return Ok(await service.AddAsync(projectId, taskId, new AttachmentUpload(form.Kind, form.File.FileName, form.File.ContentType, form.Description, form.File.Length, content), ct));
    }

    [HttpPut("attachments/{attachmentId:guid}")]
    public async Task<ActionResult<IReadOnlyList<AttachmentResponse>>> Update(Guid projectId, Guid attachmentId, AttachmentUpdateRequest request, CancellationToken ct)
        => Ok(await service.UpdateAsync(projectId, attachmentId, request, ct));

    [HttpDelete("attachments/{attachmentId:guid}")]
    public async Task<ActionResult<IReadOnlyList<AttachmentResponse>>> Delete(Guid projectId, Guid attachmentId, CancellationToken ct)
        => Ok(await service.DeleteAsync(projectId, attachmentId, ct));

    [HttpGet("attachments/{attachmentId:guid}/content")]
    public async Task<IActionResult> Download(Guid projectId, Guid attachmentId, CancellationToken ct)
    {
        var file = await service.DownloadAsync(projectId, attachmentId, ct);
        return File(file.Content, file.ContentType, file.FileName, enableRangeProcessing: true);
    }
}
