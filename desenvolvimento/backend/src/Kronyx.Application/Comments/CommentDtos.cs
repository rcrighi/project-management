using Kronyx.Domain.Comments;

namespace Kronyx.Application.Comments;

public record CommentRequest(CommentKind Kind, string Content, DateOnly? OccurredOn);

public record CommentResponse(Guid Id, Guid TaskId, CommentKind Kind, string Content, DateOnly OccurredOn, DateTime CreatedAt, DateTime? EditedAt, string CreatedBy)
{
    public static CommentResponse From(TaskComment c) => new(c.Id, c.TaskId, c.Kind, c.Content, c.OccurredOn, c.CreatedAt, c.EditedAt, c.CreatedBy);
}
