using Kronyx.Domain.Resources;
using Kronyx.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Kronyx.Infrastructure.Resources;

public class ResourceRepository(AppDbContext db) : IResourceRepository
{
    public Task<Resource?> GetByIdAsync(Guid projectId, Guid id, CancellationToken ct = default)
        => db.Resources.FirstOrDefaultAsync(r => r.ProjectId == projectId && r.Id == id, ct);

    public Task<Resource?> GetByNameAsync(Guid projectId, string name, CancellationToken ct = default)
    {
        var lower = name.ToLower();
        return db.Resources.FirstOrDefaultAsync(r => r.ProjectId == projectId && r.Name.ToLower() == lower, ct);
    }

    public async Task<IReadOnlyList<Resource>> ListAsync(Guid projectId, CancellationToken ct = default)
        => await db.Resources.AsNoTracking().Where(r => r.ProjectId == projectId).OrderBy(r => r.Name).ToListAsync(ct);

    public async Task AddAsync(Resource resource, CancellationToken ct = default)
        => await db.Resources.AddAsync(resource, ct);

    public void Remove(Resource resource) => db.Resources.Remove(resource);

    public Task SaveChangesAsync(CancellationToken ct = default) => db.SaveChangesAsync(ct);
}
