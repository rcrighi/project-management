using Kronyx.Domain.Audit;

namespace Kronyx.Application.Audit;

public interface IAuditService
{
    /// <summary>Histórico da tarefa, do mais recente para o mais antigo.</summary>
    Task<IReadOnlyList<AuditEntryResponse>> HistoryAsync(Guid projectId, Guid taskId, CancellationToken ct = default);
    /// <summary>Histórico do projeto inteiro, do mais recente para o mais antigo.</summary>
    Task<IReadOnlyList<AuditEntryResponse>> ProjectHistoryAsync(Guid projectId, int take, CancellationToken ct = default);
}

public class AuditService(IAuditRepository audit) : IAuditService
{
    public async Task<IReadOnlyList<AuditEntryResponse>> HistoryAsync(Guid projectId, Guid taskId, CancellationToken ct = default)
        => (await audit.ListByTaskAsync(projectId, taskId, ct)).Select(AuditEntryResponse.From).ToList();

    public async Task<IReadOnlyList<AuditEntryResponse>> ProjectHistoryAsync(Guid projectId, int take, CancellationToken ct = default)
        => (await audit.ListByProjectAsync(projectId, Math.Clamp(take, 1, 1000), ct)).Select(AuditEntryResponse.From).ToList();
}
