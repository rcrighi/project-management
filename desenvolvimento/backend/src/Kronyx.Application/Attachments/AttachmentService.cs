using Kronyx.Application.Common;
using Kronyx.Domain.Attachments;
using Kronyx.Domain.Common;
using Kronyx.Domain.Schedules;

namespace Kronyx.Application.Attachments;

public class AttachmentService(IAttachmentRepository attachments, IAttachmentStorage storage, IScheduleRepository schedules, ICurrentUser user, TimeProvider clock) : IAttachmentService
{
    public async Task<IReadOnlyList<AttachmentResponse>> ListAsync(Guid projectId, Guid taskId, CancellationToken ct = default)
    {
        await EnsureTaskAsync(projectId, taskId, ct);
        return await ListOfTaskAsync(projectId, taskId, ct);
    }

    public async Task<IReadOnlyList<AttachmentResponse>> AddAsync(Guid projectId, Guid taskId, AttachmentUpload upload, CancellationToken ct = default)
    {
        await EnsureTaskAsync(projectId, taskId, ct);
        var attachment = TaskAttachment.Create(projectId, taskId, upload.Kind, upload.FileName, upload.ContentType, upload.Description, upload.Length, user.Login, clock.GetUtcNow().UtcDateTime);
        var written = await storage.SaveAsync(attachment.Id, upload.Content, TaskAttachment.MaxFileBytes, ct);
        try
        {
            if (written != upload.Length) throw new DomainException("O envio do arquivo foi interrompido. Tente novamente.");
            await attachments.AddAsync(attachment, ct);
            await attachments.SaveChangesAsync(ct);
        }
        catch
        {
            storage.Delete(attachment.Id);
            throw;
        }
        return await ListOfTaskAsync(projectId, taskId, ct);
    }

    public async Task<IReadOnlyList<AttachmentResponse>> UpdateAsync(Guid projectId, Guid attachmentId, AttachmentUpdateRequest request, CancellationToken ct = default)
    {
        var attachment = await FindAsync(projectId, attachmentId, ct);
        attachment.Describe(request.Kind, request.Description);
        await attachments.SaveChangesAsync(ct);
        return await ListOfTaskAsync(projectId, attachment.TaskId, ct);
    }

    public async Task<IReadOnlyList<AttachmentResponse>> DeleteAsync(Guid projectId, Guid attachmentId, CancellationToken ct = default)
    {
        var attachment = await FindAsync(projectId, attachmentId, ct);
        attachments.Remove(attachment);
        await attachments.SaveChangesAsync(ct);
        storage.Delete(attachment.Id);
        return await ListOfTaskAsync(projectId, attachment.TaskId, ct);
    }

    public async Task<AttachmentDownload> DownloadAsync(Guid projectId, Guid attachmentId, CancellationToken ct = default)
    {
        var attachment = await FindAsync(projectId, attachmentId, ct);
        try { return new AttachmentDownload(attachment.FileName, attachment.ContentType, storage.Open(attachment.Id)); }
        catch (FileNotFoundException) { throw new NotFoundException("O arquivo deste anexo não está mais disponível."); }
    }

    private async Task EnsureTaskAsync(Guid projectId, Guid taskId, CancellationToken ct)
    {
        if ((await schedules.GetTasksAsync(projectId, ct)).All(t => t.Id != taskId))
            throw new NotFoundException("Tarefa não encontrada neste cronograma.");
    }

    private async Task<TaskAttachment> FindAsync(Guid projectId, Guid attachmentId, CancellationToken ct)
        => await attachments.GetAsync(projectId, attachmentId, ct) ?? throw new NotFoundException("Anexo não encontrado.");

    private async Task<IReadOnlyList<AttachmentResponse>> ListOfTaskAsync(Guid projectId, Guid taskId, CancellationToken ct)
        => (await attachments.ListByTaskAsync(projectId, taskId, ct)).Select(AttachmentResponse.From).ToList();
}
