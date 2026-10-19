using Kronyx.Domain.Attachments;

namespace Kronyx.Application.Attachments;

/// <summary>Arquivo recebido para anexar: os bytes chegam como fluxo (multipart), sem carregar tudo na memória.</summary>
public record AttachmentUpload(AttachmentKind Kind, string FileName, string? ContentType, string? Description, long Length, Stream Content);

public record AttachmentUpdateRequest(AttachmentKind Kind, string? Description);

public record AttachmentResponse(Guid Id, Guid TaskId, AttachmentKind Kind, string FileName, string ContentType, long SizeBytes, string Description, DateTime CreatedAt, string CreatedBy)
{
    public static AttachmentResponse From(AttachmentSummary a) => new(a.Id, a.TaskId, a.Kind, a.FileName, a.ContentType, a.SizeBytes, a.Description, a.CreatedAt, a.CreatedBy);
}

/// <summary>Arquivo para baixar: quem recebe é responsável por fechar o fluxo.</summary>
public record AttachmentDownload(string FileName, string ContentType, Stream Content);
