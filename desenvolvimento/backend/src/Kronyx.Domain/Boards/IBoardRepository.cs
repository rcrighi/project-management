namespace Kronyx.Domain.Boards;

public interface IBoardRepository
{
    Task<IReadOnlyList<BoardColumn>> GetColumnsAsync(Guid projectId, CancellationToken ct = default);
    Task AddRangeAsync(IEnumerable<BoardColumn> columns, CancellationToken ct = default);
    void RemoveRange(IEnumerable<BoardColumn> columns);
    Task SaveChangesAsync(CancellationToken ct = default);
}
