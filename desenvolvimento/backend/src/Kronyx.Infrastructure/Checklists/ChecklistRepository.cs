using Kronyx.Domain.Checklists;
using Kronyx.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Kronyx.Infrastructure.Checklists;

public class ChecklistRepository(AppDbContext db) : IChecklistRepository
{
    public async Task<IReadOnlyList<ChecklistItem>> ListByTaskAsync(Guid projectId, Guid taskId, CancellationToken ct = default)
        => await db.ChecklistItems.Where(i => i.ProjectId == projectId && i.TaskId == taskId)
            .OrderBy(i => i.Position).ThenBy(i => i.CreatedAt).ToListAsync(ct);

    public Task<ChecklistItem?> GetAsync(Guid projectId, Guid itemId, CancellationToken ct = default)
        => db.ChecklistItems.FirstOrDefaultAsync(i => i.ProjectId == projectId && i.Id == itemId, ct);

    public async Task AddAsync(ChecklistItem item, CancellationToken ct = default) => await db.ChecklistItems.AddAsync(item, ct);

    public void Remove(ChecklistItem item) => db.ChecklistItems.Remove(item);

    public Task SaveChangesAsync(CancellationToken ct = default) => db.SaveChangesAsync(ct);
}
