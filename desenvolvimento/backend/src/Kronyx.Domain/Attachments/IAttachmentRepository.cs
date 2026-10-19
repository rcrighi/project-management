namespace Kronyx.Domain.Attachments;

public interface IAttachmentRepository
{
    /// <summary>Anexos da tarefa sem o conteúdo, do mais recente para o mais antigo.</summary>
    Task<IReadOnlyList<AttachmentSummary>> ListByTaskAsync(Guid projectId, Guid taskId, CancellationToken ct = default);
    /// <summary>Ids de todos os anexos do projeto (para apagar os arquivos quando o projeto é excluído).</summary>
    Task<IReadOnlyList<Guid>> ListIdsByProjectAsync(Guid projectId, CancellationToken ct = default);
    /// <summary>Ids dos anexos das tarefas indicadas (para apagar os arquivos quando as tarefas são excluídas).</summary>
    Task<IReadOnlyList<Guid>> ListIdsByTasksAsync(Guid projectId, IReadOnlyCollection<Guid> taskIds, CancellationToken ct = default);
    Task<IReadOnlyList<Guid>> ListAllIdsAsync(CancellationToken ct = default);
    Task<TaskAttachment?> GetAsync(Guid projectId, Guid attachmentId, CancellationToken ct = default);
    Task AddAsync(TaskAttachment attachment, CancellationToken ct = default);
    void Remove(TaskAttachment attachment);
    Task SaveChangesAsync(CancellationToken ct = default);
}
