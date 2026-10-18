namespace Kronyx.Domain.SourceControl;

public interface IScmConnectionRepository
{
    Task<IReadOnlyList<ScmConnection>> ListAsync(CancellationToken ct = default);
    Task<ScmConnection?> GetAsync(Guid id, CancellationToken ct = default);
    Task AddAsync(ScmConnection connection, CancellationToken ct = default);
    void Remove(ScmConnection connection);
    Task SaveChangesAsync(CancellationToken ct = default);
}
