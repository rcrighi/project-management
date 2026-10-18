namespace Kronyx.Domain.Mentions;

public interface IUserNotificationRepository
{
    /// <summary>Avisos do usuário, do mais recente para o mais antigo.</summary>
    Task<IReadOnlyList<UserNotification>> ListAsync(string login, int take, CancellationToken ct = default);
    Task<int> CountUnreadAsync(string login, CancellationToken ct = default);
    Task<UserNotification?> GetAsync(string login, Guid id, CancellationToken ct = default);
    Task<IReadOnlyList<UserNotification>> ListUnreadAsync(string login, CancellationToken ct = default);
    Task AddRangeAsync(IEnumerable<UserNotification> items, CancellationToken ct = default);
    Task SaveChangesAsync(CancellationToken ct = default);
}
