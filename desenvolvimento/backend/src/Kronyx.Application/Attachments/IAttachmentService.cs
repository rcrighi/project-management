namespace Kronyx.Application.Attachments;

/// <summary>Adicionar, alterar e remover devolvem a lista atualizada de anexos da tarefa (mais recentes primeiro).</summary>
public interface IAttachmentService
{
    Task<IReadOnlyList<AttachmentResponse>> ListAsync(Guid projectId, Guid taskId, CancellationToken ct = default);
    Task<IReadOnlyList<AttachmentResponse>> AddAsync(Guid projectId, Guid taskId, AttachmentUpload upload, CancellationToken ct = default);
    Task<IReadOnlyList<AttachmentResponse>> UpdateAsync(Guid projectId, Guid attachmentId, AttachmentUpdateRequest request, CancellationToken ct = default);
    Task<IReadOnlyList<AttachmentResponse>> DeleteAsync(Guid projectId, Guid attachmentId, CancellationToken ct = default);
    Task<AttachmentDownload> DownloadAsync(Guid projectId, Guid attachmentId, CancellationToken ct = default);
}
