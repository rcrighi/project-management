using Kronyx.Domain.Users;
using Kronyx.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Kronyx.Infrastructure.Users;

public class UserRepository(AppDbContext db) : IUserRepository
{
    public Task<User?> GetByLoginAsync(string login, CancellationToken ct = default)
        => db.Users.FirstOrDefaultAsync(u => u.Login == login, ct);

    public async Task<IReadOnlyList<User>> ListActiveAsync(CancellationToken ct = default)
        => await db.Users.Where(u => u.Active).OrderBy(u => u.Name).ToListAsync(ct);

    public Task<bool> AnyAsync(CancellationToken ct = default) => db.Users.AnyAsync(ct);

    public async Task AddAsync(User user, CancellationToken ct = default) => await db.Users.AddAsync(user, ct);

    public Task SaveChangesAsync(CancellationToken ct = default) => db.SaveChangesAsync(ct);
}
