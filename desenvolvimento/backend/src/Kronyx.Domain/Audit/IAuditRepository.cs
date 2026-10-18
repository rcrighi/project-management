namespace Kronyx.Domain.Audit;

public interface IAuditRepository
{
    Task<IReadOnlyList<TaskAuditEntry>> ListByTaskAsync(Guid projectId, Guid taskId, CancellationToken ct = default);
    /// <summary>Histórico de auditoria do projeto, do mais recente para o mais antigo.</summary>
    Task<IReadOnlyList<TaskAuditEntry>> ListByProjectAsync(Guid projectId, int take, CancellationToken ct = default);
    Task AddRangeAsync(IEnumerable<TaskAuditEntry> entries, CancellationToken ct = default);
}
