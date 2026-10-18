using Kronyx.Domain.SourceControl;
using Kronyx.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Kronyx.Infrastructure.SourceControl;

public class ScmConnectionRepository(AppDbContext db) : IScmConnectionRepository
{
    public async Task<IReadOnlyList<ScmConnection>> ListAsync(CancellationToken ct = default)
        => await db.ScmConnections.OrderBy(c => c.Name).ToListAsync(ct);

    public Task<ScmConnection?> GetAsync(Guid id, CancellationToken ct = default) => db.ScmConnections.FirstOrDefaultAsync(c => c.Id == id, ct);

    public async Task AddAsync(ScmConnection connection, CancellationToken ct = default) => await db.ScmConnections.AddAsync(connection, ct);

    public void Remove(ScmConnection connection) => db.ScmConnections.Remove(connection);

    public Task SaveChangesAsync(CancellationToken ct = default) => db.SaveChangesAsync(ct);
}
