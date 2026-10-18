using Kronyx.Domain.Notifications;
using Kronyx.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Kronyx.Infrastructure.Notifications;

public class ProjectNotificationSettingsRepository(AppDbContext db) : IProjectNotificationSettingsRepository
{
    public Task<ProjectNotificationSettings?> GetAsync(Guid projectId, CancellationToken ct = default)
        => db.ProjectNotificationSettings.FirstOrDefaultAsync(s => s.ProjectId == projectId, ct);

    public async Task<IReadOnlyDictionary<Guid, ProjectNotificationSettings>> ListAsync(IReadOnlyCollection<Guid> projectIds, CancellationToken ct = default)
        => await db.ProjectNotificationSettings.Where(s => projectIds.Contains(s.ProjectId)).ToDictionaryAsync(s => s.ProjectId, ct);

    public async Task<IReadOnlyList<ProjectNotificationSettings>> ListWithTaskUpdatesAsync(CancellationToken ct = default)
        => await db.ProjectNotificationSettings.Where(s => s.TaskUpdateDays != null).ToListAsync(ct);

    public async Task AddAsync(ProjectNotificationSettings settings, CancellationToken ct = default) => await db.ProjectNotificationSettings.AddAsync(settings, ct);

    public Task SaveChangesAsync(CancellationToken ct = default) => db.SaveChangesAsync(ct);
}
