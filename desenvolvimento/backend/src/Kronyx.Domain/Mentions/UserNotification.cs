using Kronyx.Domain.Common;

namespace Kronyx.Domain.Mentions;

/// <summary>Aviso dentro do sistema para um usuário: hoje, a menção (@usuário) num registro do diário.</summary>
public class UserNotification : Entity
{
    public const int MaxMessageLength = 300;

    public string RecipientLogin { get; private set; } = string.Empty;
    public Guid ProjectId { get; private set; }
    public Guid TaskId { get; private set; }
    public Guid CommentId { get; private set; }
    public string Actor { get; private set; } = string.Empty;
    public string TaskName { get; private set; } = string.Empty;
    public string Message { get; private set; } = string.Empty;
    public DateTime CreatedAt { get; private set; }
    public DateTime? ReadAt { get; private set; }

    private UserNotification() { }

    public static UserNotification Mention(string recipientLogin, Guid projectId, Guid taskId, Guid commentId, string actor, string taskName, string message, DateTime now)
        => new()
        {
            RecipientLogin = recipientLogin, ProjectId = projectId, TaskId = taskId, CommentId = commentId, Actor = actor,
            TaskName = taskName.Length > 200 ? taskName[..200] : taskName,
            Message = message.Length > MaxMessageLength ? message[..MaxMessageLength] : message,
            CreatedAt = now,
        };

    public void MarkRead(DateTime now) => ReadAt ??= now;
}
