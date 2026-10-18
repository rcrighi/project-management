namespace Kronyx.Domain.Notifications;

public interface IProjectNotificationSettingsRepository
{
    Task<ProjectNotificationSettings?> GetAsync(Guid projectId, CancellationToken ct = default);
    /// <summary>Configurações dos projetos informados (projetos sem registro ficam de fora).</summary>
    Task<IReadOnlyDictionary<Guid, ProjectNotificationSettings>> ListAsync(IReadOnlyCollection<Guid> projectIds, CancellationToken ct = default);
    /// <summary>Projetos com o acompanhamento de atividades ligado (lembrete diário).</summary>
    Task<IReadOnlyList<ProjectNotificationSettings>> ListWithTaskUpdatesAsync(CancellationToken ct = default);
    Task AddAsync(ProjectNotificationSettings settings, CancellationToken ct = default);
    Task SaveChangesAsync(CancellationToken ct = default);
}
