using Kronyx.Domain.Notifications;
using Kronyx.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Kronyx.Infrastructure.Notifications;

public class NotificationRepository(AppDbContext db) : INotificationRepository
{
    private const int KeepLogs = 100;

    public async Task<IReadOnlyList<NotificationGroup>> ListGroupsAsync(Guid projectId, CancellationToken ct = default)
        => await db.NotificationGroups.AsNoTracking().Where(g => g.ProjectId == projectId).OrderBy(g => g.Name).ToListAsync(ct);

    public Task<NotificationGroup?> GetGroupAsync(Guid projectId, Guid id, CancellationToken ct = default)
        => db.NotificationGroups.FirstOrDefaultAsync(g => g.ProjectId == projectId && g.Id == id, ct);

    public async Task AddGroupAsync(NotificationGroup group, CancellationToken ct = default) => await db.NotificationGroups.AddAsync(group, ct);

    public void RemoveGroup(NotificationGroup group) => db.NotificationGroups.Remove(group);

    public async Task AddLogAsync(NotificationLog log, CancellationToken ct = default)
    {
        await db.NotificationLogs.AddAsync(log, ct);
        await db.SaveChangesAsync(ct);
        var old = await db.NotificationLogs.Where(l => l.ProjectId == log.ProjectId).OrderByDescending(l => l.At).Skip(KeepLogs).ToListAsync(ct);
        if (old.Count > 0) { db.NotificationLogs.RemoveRange(old); await db.SaveChangesAsync(ct); }
    }

    public async Task<IReadOnlyList<NotificationLog>> ListLogAsync(Guid projectId, int take, CancellationToken ct = default)
        => await db.NotificationLogs.AsNoTracking().Where(l => l.ProjectId == projectId).OrderByDescending(l => l.At).Take(take).ToListAsync(ct);

    public Task SaveChangesAsync(CancellationToken ct = default) => db.SaveChangesAsync(ct);
}
