using Kronyx.Domain.Attachments;
using Kronyx.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Kronyx.Infrastructure.Attachments;

public class AttachmentRepository(AppDbContext db) : IAttachmentRepository
{
    public async Task<IReadOnlyList<AttachmentSummary>> ListByTaskAsync(Guid projectId, Guid taskId, CancellationToken ct = default)
        => await db.TaskAttachments.Where(a => a.ProjectId == projectId && a.TaskId == taskId)
            .OrderByDescending(a => a.CreatedAt)
            .Select(a => new AttachmentSummary(a.Id, a.ProjectId, a.TaskId, a.Kind, a.FileName, a.ContentType, a.SizeBytes, a.Description, a.CreatedAt, a.CreatedBy))
            .ToListAsync(ct);

    public async Task<IReadOnlyList<Guid>> ListIdsByProjectAsync(Guid projectId, CancellationToken ct = default)
        => await db.TaskAttachments.Where(a => a.ProjectId == projectId).Select(a => a.Id).ToListAsync(ct);

    public async Task<IReadOnlyList<Guid>> ListIdsByTasksAsync(Guid projectId, IReadOnlyCollection<Guid> taskIds, CancellationToken ct = default)
        => taskIds.Count == 0 ? [] : await db.TaskAttachments.Where(a => a.ProjectId == projectId && taskIds.Contains(a.TaskId)).Select(a => a.Id).ToListAsync(ct);

    public async Task<IReadOnlyList<Guid>> ListAllIdsAsync(CancellationToken ct = default)
        => await db.TaskAttachments.Select(a => a.Id).ToListAsync(ct);

    public Task<TaskAttachment?> GetAsync(Guid projectId, Guid attachmentId, CancellationToken ct = default)
        => db.TaskAttachments.FirstOrDefaultAsync(a => a.ProjectId == projectId && a.Id == attachmentId, ct);

    public async Task AddAsync(TaskAttachment attachment, CancellationToken ct = default) => await db.TaskAttachments.AddAsync(attachment, ct);

    public void Remove(TaskAttachment attachment) => db.TaskAttachments.Remove(attachment);

    public Task SaveChangesAsync(CancellationToken ct = default) => db.SaveChangesAsync(ct);
}
