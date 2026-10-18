using Kronyx.Domain.Common;

namespace Kronyx.Domain.Comments;

/// <summary>Natureza do registro no diário: ajuda a filtrar a base de conhecimento depois.</summary>
public enum CommentKind { Daily, Checkpoint, Decision, Risk, Learning, Note }

/// <summary>Entrada do diário do projeto, registrada numa atividade (dailys, checkpoints, decisões...).</summary>
public class TaskComment : Entity
{
    public const int MaxContentLength = 4000;

    public Guid ProjectId { get; private set; }
    public Guid TaskId { get; private set; }
    public CommentKind Kind { get; private set; }
    public string Content { get; private set; } = string.Empty;
    /// <summary>Dia em que o fato aconteceu (pode ser anterior ao registro).</summary>
    public DateOnly OccurredOn { get; private set; }
    public DateTime CreatedAt { get; private set; } = DateTime.UtcNow;
    public DateTime? EditedAt { get; private set; }
    public string CreatedBy { get; private set; } = string.Empty;

    private TaskComment() { }

    public static TaskComment Create(Guid projectId, Guid taskId, CommentKind kind, string content, DateOnly occurredOn, string createdBy)
    {
        var comment = new TaskComment { ProjectId = projectId, TaskId = taskId, CreatedBy = (createdBy ?? string.Empty).Trim() };
        comment.Apply(kind, content, occurredOn);
        return comment;
    }

    public void Edit(CommentKind kind, string content, DateOnly occurredOn, DateTime now)
    {
        Apply(kind, content, occurredOn);
        EditedAt = now;
    }

    private void Apply(CommentKind kind, string content, DateOnly occurredOn)
    {
        if (!Enum.IsDefined(kind)) throw new DomainException("Tipo de registro inválido.");
        var text = (content ?? string.Empty).Trim();
        if (text.Length == 0) throw new DomainException("Escreva o comentário.");
        if (text.Length > MaxContentLength) throw new DomainException($"O comentário deve ter no máximo {MaxContentLength} caracteres.");
        Kind = kind;
        Content = text;
        OccurredOn = occurredOn;
    }
}
