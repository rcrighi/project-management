using Kronyx.Domain.Comments;
using Kronyx.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Kronyx.Infrastructure.Comments;

public class CommentRepository(AppDbContext db) : ICommentRepository
{
    public async Task<IReadOnlyList<TaskComment>> ListByTaskAsync(Guid projectId, Guid taskId, CancellationToken ct = default)
        => await db.TaskComments.Where(c => c.ProjectId == projectId && c.TaskId == taskId)
            .OrderByDescending(c => c.OccurredOn).ThenByDescending(c => c.CreatedAt).ToListAsync(ct);

    public async Task<IReadOnlyList<TaskComment>> ListByProjectAsync(Guid projectId, int take, CancellationToken ct = default)
        => await db.TaskComments.Where(c => c.ProjectId == projectId).OrderByDescending(c => c.OccurredOn).ThenByDescending(c => c.CreatedAt).Take(take).ToListAsync(ct);

    public Task<TaskComment?> GetAsync(Guid projectId, Guid commentId, CancellationToken ct = default)
        => db.TaskComments.FirstOrDefaultAsync(c => c.ProjectId == projectId && c.Id == commentId, ct);

    public async Task AddAsync(TaskComment comment, CancellationToken ct = default) => await db.TaskComments.AddAsync(comment, ct);

    public void Remove(TaskComment comment) => db.TaskComments.Remove(comment);

    public Task SaveChangesAsync(CancellationToken ct = default) => db.SaveChangesAsync(ct);
}
