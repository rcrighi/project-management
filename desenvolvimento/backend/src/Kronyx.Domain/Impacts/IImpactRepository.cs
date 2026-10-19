namespace Kronyx.Domain.Impacts;

public interface IImpactRepository
{
    Task<IReadOnlyList<TaskImpact>> ListByProjectAsync(Guid projectId, CancellationToken ct = default);
    Task<TaskImpact?> GetAsync(Guid projectId, Guid impactId, CancellationToken ct = default);
    Task<IReadOnlyList<ImpactReason>> ListReasonsAsync(Guid projectId, CancellationToken ct = default);
    Task<ImpactReason?> GetReasonAsync(Guid projectId, Guid reasonId, CancellationToken ct = default);
    Task AddReasonAsync(ImpactReason reason, CancellationToken ct = default);
    void RemoveReason(ImpactReason reason);
    Task AddAsync(TaskImpact impact, CancellationToken ct = default);
    void Remove(TaskImpact impact);
    void RemoveRange(IEnumerable<TaskImpact> impacts);
    Task SaveChangesAsync(CancellationToken ct = default);
}
