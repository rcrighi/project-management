namespace Kronyx.Domain.Ai;

public interface IAiAccountRepository
{
    Task<IReadOnlyList<AiAccount>> ListAsync(CancellationToken ct = default);
    Task<AiAccount?> GetAsync(Guid id, CancellationToken ct = default);
    Task AddAsync(AiAccount account, CancellationToken ct = default);
    void Remove(AiAccount account);
    Task SaveChangesAsync(CancellationToken ct = default);
}
