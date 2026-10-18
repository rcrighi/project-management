using Kronyx.Application.Audit;
using Kronyx.Application.Common;
using Kronyx.Application.Mentions;
using Kronyx.Application.Notifications;
using Kronyx.Domain.Audit;
using Kronyx.Domain.Comments;
using Kronyx.Domain.Notifications;
using Kronyx.Domain.Schedules;

namespace Kronyx.Application.Comments;

public class CommentService(ICommentRepository comments, IScheduleRepository schedules, IAuditRepository audit, INotificationPublisher notifier, IMentionService mentions, ICurrentUser user, TimeProvider clock) : ICommentService
{
    public async Task<IReadOnlyList<CommentResponse>> ListAsync(Guid projectId, Guid taskId, CancellationToken ct = default)
    {
        await EnsureTaskAsync(projectId, taskId, ct);
        return await ListOfTaskAsync(projectId, taskId, ct);
    }

    public async Task<IReadOnlyList<CommentResponse>> AddAsync(Guid projectId, Guid taskId, CommentRequest request, string author, CancellationToken ct = default)
    {
        await EnsureTaskAsync(projectId, taskId, ct);
        var comment = TaskComment.Create(projectId, taskId, request.Kind, request.Content, request.OccurredOn ?? Today(), author);
        await comments.AddAsync(comment, ct);
        var taskName = await TaskNameAsync(projectId, taskId, ct);
        await audit.AddRangeAsync([AuditTrail.CommentAdded(comment, taskName, user.Login, Now())], ct);
        await mentions.NotifyAsync(comment, taskName, author, null, ct);
        await comments.SaveChangesAsync(ct);
        Notify(projectId, "Novo registro no diário", taskName, comment);
        return await ListOfTaskAsync(projectId, taskId, ct);
    }

    public async Task<IReadOnlyList<CommentResponse>> UpdateAsync(Guid projectId, Guid commentId, CommentRequest request, CancellationToken ct = default)
    {
        var comment = await FindAsync(projectId, commentId, ct);
        var before = AuditTrail.Copy(comment);
        var previousContent = comment.Content;
        comment.Edit(request.Kind, request.Content, request.OccurredOn ?? comment.OccurredOn, clock.GetUtcNow().UtcDateTime);
        var editedName = await TaskNameAsync(projectId, comment.TaskId, ct);
        var edited = AuditTrail.CommentEdited(before, comment, editedName, user.Login, Now());
        if (edited is { } entry) await audit.AddRangeAsync([entry], ct);
        await mentions.NotifyAsync(comment, editedName, user.Login, previousContent, ct);
        await comments.SaveChangesAsync(ct);
        if (edited is not null) Notify(projectId, "Registro do diário alterado", editedName, comment);
        return await ListOfTaskAsync(projectId, comment.TaskId, ct);
    }

    public async Task<IReadOnlyList<CommentResponse>> DeleteAsync(Guid projectId, Guid commentId, CancellationToken ct = default)
    {
        var comment = await FindAsync(projectId, commentId, ct);
        comments.Remove(comment);
        var removedName = await TaskNameAsync(projectId, comment.TaskId, ct);
        await audit.AddRangeAsync([AuditTrail.CommentRemoved(comment, removedName, user.Login, Now())], ct);
        await comments.SaveChangesAsync(ct);
        Notify(projectId, "Registro do diário removido", removedName, comment);
        return await ListOfTaskAsync(projectId, comment.TaskId, ct);
    }

    private void Notify(Guid projectId, string title, string taskName, TaskComment c)
        => notifier.Publish(NotificationEvents.Of(projectId, NotificationCategory.Comments, $"{title}: {taskName}", user.Login,
            $"Tarefa \"{taskName}\" ({c.Kind}): {NotificationEvents.Clip(c.Content)}"));

    private DateTime Now() => clock.GetUtcNow().UtcDateTime;

    private async Task<string> TaskNameAsync(Guid projectId, Guid taskId, CancellationToken ct)
        => (await schedules.GetTasksAsync(projectId, ct)).FirstOrDefault(t => t.Id == taskId)?.Name ?? string.Empty;

    private DateOnly Today() => DateOnly.FromDateTime(clock.GetLocalNow().DateTime);

    private async Task EnsureTaskAsync(Guid projectId, Guid taskId, CancellationToken ct)
    {
        if ((await schedules.GetTasksAsync(projectId, ct)).All(t => t.Id != taskId))
            throw new NotFoundException("Tarefa não encontrada neste cronograma.");
    }

    private async Task<TaskComment> FindAsync(Guid projectId, Guid commentId, CancellationToken ct)
        => await comments.GetAsync(projectId, commentId, ct) ?? throw new NotFoundException("Comentário não encontrado.");

    private async Task<IReadOnlyList<CommentResponse>> ListOfTaskAsync(Guid projectId, Guid taskId, CancellationToken ct)
        => (await comments.ListByTaskAsync(projectId, taskId, ct)).Select(CommentResponse.From).ToList();
}
