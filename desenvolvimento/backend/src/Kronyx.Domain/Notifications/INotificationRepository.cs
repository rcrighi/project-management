namespace Kronyx.Domain.Notifications;

public interface INotificationRepository
{
    Task<IReadOnlyList<NotificationGroup>> ListGroupsAsync(Guid projectId, CancellationToken ct = default);
    Task<NotificationGroup?> GetGroupAsync(Guid projectId, Guid id, CancellationToken ct = default);
    Task AddGroupAsync(NotificationGroup group, CancellationToken ct = default);
    void RemoveGroup(NotificationGroup group);
    /// <summary>Guarda o registro e mantém apenas os mais recentes do projeto.</summary>
    Task AddLogAsync(NotificationLog log, CancellationToken ct = default);
    Task<IReadOnlyList<NotificationLog>> ListLogAsync(Guid projectId, int take, CancellationToken ct = default);
    Task SaveChangesAsync(CancellationToken ct = default);
}
