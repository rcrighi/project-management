using Kronyx.Domain.Progress;
using Kronyx.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Kronyx.Infrastructure.Progress;

public class ProgressRepository(AppDbContext db) : IProgressRepository
{
    public async Task<IReadOnlyList<ProgressSnapshot>> ListAsync(Guid projectId, CancellationToken ct = default)
        => await db.ProgressSnapshots.AsNoTracking().Where(s => s.ProjectId == projectId).OrderBy(s => s.Date).ToListAsync(ct);

    public async Task<bool> RecordAsync(Guid projectId, DateOnly date, int percentComplete, int totalTasks, int doneTasks, CancellationToken ct = default)
    {
        var existing = await db.ProgressSnapshots.FirstOrDefaultAsync(s => s.ProjectId == projectId && s.Date == date, ct);
        if (existing is null)
        {
            await db.ProgressSnapshots.AddAsync(ProgressSnapshot.Create(projectId, date, percentComplete, totalTasks, doneTasks), ct);
            return true;
        }
        return existing.Update(percentComplete, totalTasks, doneTasks);
    }
}
