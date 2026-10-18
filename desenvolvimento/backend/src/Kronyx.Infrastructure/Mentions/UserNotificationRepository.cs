using Kronyx.Domain.Mentions;
using Kronyx.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Kronyx.Infrastructure.Mentions;

public class UserNotificationRepository(AppDbContext db) : IUserNotificationRepository
{
    public async Task<IReadOnlyList<UserNotification>> ListAsync(string login, int take, CancellationToken ct = default)
        => await db.UserNotifications.Where(n => n.RecipientLogin == login).OrderByDescending(n => n.CreatedAt).Take(take).ToListAsync(ct);

    public Task<int> CountUnreadAsync(string login, CancellationToken ct = default)
        => db.UserNotifications.CountAsync(n => n.RecipientLogin == login && n.ReadAt == null, ct);

    public Task<UserNotification?> GetAsync(string login, Guid id, CancellationToken ct = default)
        => db.UserNotifications.FirstOrDefaultAsync(n => n.RecipientLogin == login && n.Id == id, ct);

    public async Task<IReadOnlyList<UserNotification>> ListUnreadAsync(string login, CancellationToken ct = default)
        => await db.UserNotifications.Where(n => n.RecipientLogin == login && n.ReadAt == null).ToListAsync(ct);

    public async Task AddRangeAsync(IEnumerable<UserNotification> items, CancellationToken ct = default) => await db.UserNotifications.AddRangeAsync(items, ct);

    public Task SaveChangesAsync(CancellationToken ct = default) => db.SaveChangesAsync(ct);
}
