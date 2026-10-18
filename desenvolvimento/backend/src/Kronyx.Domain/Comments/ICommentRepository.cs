namespace Kronyx.Domain.Comments;

public interface ICommentRepository
{
    Task<IReadOnlyList<TaskComment>> ListByTaskAsync(Guid projectId, Guid taskId, CancellationToken ct = default);
    /// <summary>Registros do diário do projeto, do mais recente para o mais antigo.</summary>
    Task<IReadOnlyList<TaskComment>> ListByProjectAsync(Guid projectId, int take, CancellationToken ct = default);
    Task<TaskComment?> GetAsync(Guid projectId, Guid commentId, CancellationToken ct = default);
    Task AddAsync(TaskComment comment, CancellationToken ct = default);
    void Remove(TaskComment comment);
    Task SaveChangesAsync(CancellationToken ct = default);
}
