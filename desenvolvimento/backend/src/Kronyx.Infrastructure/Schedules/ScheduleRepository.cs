using Kronyx.Domain.Schedules;
using Kronyx.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Kronyx.Infrastructure.Schedules;

public class ScheduleRepository(AppDbContext db) : IScheduleRepository
{
    public async Task<IReadOnlyList<ScheduleTask>> GetTasksAsync(Guid projectId, CancellationToken ct = default)
        => await db.ScheduleTasks.Where(t => t.ProjectId == projectId).OrderBy(t => t.Position).ToListAsync(ct);

    public async Task AddRangeAsync(IEnumerable<ScheduleTask> tasks, CancellationToken ct = default)
        => await db.ScheduleTasks.AddRangeAsync(tasks, ct);

    public void RemoveRange(IEnumerable<ScheduleTask> tasks) => db.ScheduleTasks.RemoveRange(tasks);

    public Task SaveChangesAsync(CancellationToken ct = default) => db.SaveChangesAsync(ct);
}
