namespace Kronyx.Application.Comments;

/// <summary>Toda operação devolve a lista atualizada de comentários da tarefa (mais recentes primeiro).</summary>
public interface ICommentService
{
    Task<IReadOnlyList<CommentResponse>> ListAsync(Guid projectId, Guid taskId, CancellationToken ct = default);
    Task<IReadOnlyList<CommentResponse>> AddAsync(Guid projectId, Guid taskId, CommentRequest request, string author, CancellationToken ct = default);
    Task<IReadOnlyList<CommentResponse>> UpdateAsync(Guid projectId, Guid commentId, CommentRequest request, CancellationToken ct = default);
    Task<IReadOnlyList<CommentResponse>> DeleteAsync(Guid projectId, Guid commentId, CancellationToken ct = default);
}
