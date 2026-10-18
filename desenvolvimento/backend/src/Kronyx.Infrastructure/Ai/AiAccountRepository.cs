using Kronyx.Domain.Ai;
using Kronyx.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Kronyx.Infrastructure.Ai;

public class AiAccountRepository(AppDbContext db) : IAiAccountRepository
{
    public async Task<IReadOnlyList<AiAccount>> ListAsync(CancellationToken ct = default)
        => await db.AiAccounts.OrderBy(a => a.Name).ToListAsync(ct);

    public Task<AiAccount?> GetAsync(Guid id, CancellationToken ct = default) => db.AiAccounts.FirstOrDefaultAsync(a => a.Id == id, ct);

    public async Task AddAsync(AiAccount account, CancellationToken ct = default) => await db.AiAccounts.AddAsync(account, ct);

    public void Remove(AiAccount account) => db.AiAccounts.Remove(account);

    public Task SaveChangesAsync(CancellationToken ct = default) => db.SaveChangesAsync(ct);
}
