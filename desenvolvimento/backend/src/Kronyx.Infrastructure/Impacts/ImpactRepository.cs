using Kronyx.Domain.Impacts;
using Kronyx.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Kronyx.Infrastructure.Impacts;

public class ImpactRepository(AppDbContext db) : IImpactRepository
{
    public async Task<IReadOnlyList<TaskImpact>> ListByProjectAsync(Guid projectId, CancellationToken ct = default)
        => await db.TaskImpacts.Where(i => i.ProjectId == projectId).OrderBy(i => i.CreatedAt).ToListAsync(ct);

    public Task<TaskImpact?> GetAsync(Guid projectId, Guid impactId, CancellationToken ct = default)
        => db.TaskImpacts.FirstOrDefaultAsync(i => i.ProjectId == projectId && i.Id == impactId, ct);

    public async Task<IReadOnlyList<ImpactReason>> ListReasonsAsync(Guid projectId, CancellationToken ct = default)
        => await db.ImpactReasons.Where(r => r.ProjectId == projectId).OrderBy(r => r.Name).ToListAsync(ct);

    public Task<ImpactReason?> GetReasonAsync(Guid projectId, Guid reasonId, CancellationToken ct = default)
        => db.ImpactReasons.FirstOrDefaultAsync(r => r.ProjectId == projectId && r.Id == reasonId, ct);

    public async Task AddReasonAsync(ImpactReason reason, CancellationToken ct = default) => await db.ImpactReasons.AddAsync(reason, ct);

    public void RemoveReason(ImpactReason reason) => db.ImpactReasons.Remove(reason);

    public async Task AddAsync(TaskImpact impact, CancellationToken ct = default) => await db.TaskImpacts.AddAsync(impact, ct);

    public void Remove(TaskImpact impact) => db.TaskImpacts.Remove(impact);

    public void RemoveRange(IEnumerable<TaskImpact> impacts) => db.TaskImpacts.RemoveRange(impacts);

    public Task SaveChangesAsync(CancellationToken ct = default) => db.SaveChangesAsync(ct);
}
