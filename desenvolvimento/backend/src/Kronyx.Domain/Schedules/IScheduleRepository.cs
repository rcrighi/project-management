namespace Kronyx.Domain.Schedules;

public interface IScheduleRepository
{
    Task<IReadOnlyList<ScheduleTask>> GetTasksAsync(Guid projectId, CancellationToken ct = default);
    Task AddRangeAsync(IEnumerable<ScheduleTask> tasks, CancellationToken ct = default);
    void RemoveRange(IEnumerable<ScheduleTask> tasks);
    Task SaveChangesAsync(CancellationToken ct = default);
}
