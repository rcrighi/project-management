using Kronyx.Domain.Audit;
using Kronyx.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Kronyx.Infrastructure.Audit;

public class AuditRepository(AppDbContext db) : IAuditRepository
{
    public async Task<IReadOnlyList<TaskAuditEntry>> ListByTaskAsync(Guid projectId, Guid taskId, CancellationToken ct = default)
        => await db.TaskAudit.Where(e => e.ProjectId == projectId && e.TaskId == taskId).OrderByDescending(e => e.At).ToListAsync(ct);

    public async Task<IReadOnlyList<TaskAuditEntry>> ListByProjectAsync(Guid projectId, int take, CancellationToken ct = default)
        => await db.TaskAudit.Where(e => e.ProjectId == projectId).OrderByDescending(e => e.At).Take(take).ToListAsync(ct);

    public async Task AddRangeAsync(IEnumerable<TaskAuditEntry> entries, CancellationToken ct = default) => await db.TaskAudit.AddRangeAsync(entries, ct);
}
