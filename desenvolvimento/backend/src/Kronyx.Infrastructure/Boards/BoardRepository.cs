using Kronyx.Domain.Boards;
using Kronyx.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Kronyx.Infrastructure.Boards;

public class BoardRepository(AppDbContext db) : IBoardRepository
{
    public async Task<IReadOnlyList<BoardColumn>> GetColumnsAsync(Guid projectId, CancellationToken ct = default)
        => await db.BoardColumns.Where(c => c.ProjectId == projectId).OrderBy(c => c.Position).ToListAsync(ct);

    public async Task AddRangeAsync(IEnumerable<BoardColumn> columns, CancellationToken ct = default)
        => await db.BoardColumns.AddRangeAsync(columns, ct);

    public void RemoveRange(IEnumerable<BoardColumn> columns) => db.BoardColumns.RemoveRange(columns);

    public Task SaveChangesAsync(CancellationToken ct = default) => db.SaveChangesAsync(ct);
}
