using Kronyx.Domain.Common;

namespace Kronyx.Domain.Audit;

public enum AuditAction { Created, Updated, StatusChanged, Moved, Indented, Outdented, Deleted, Recalculated,
    CommentAdded, CommentEdited, CommentRemoved, ImpactAdded, ImpactEdited, ImpactResolved, ImpactReopened, ImpactRemoved }

/// <summary>Uma linha do histórico de auditoria de uma tarefa: quem mudou o quê e quando.</summary>
public class TaskAuditEntry : Entity
{
    public Guid ProjectId { get; private set; }
    /// <summary>Sem chave estrangeira: o histórico de uma tarefa excluída é preservado.</summary>
    public Guid TaskId { get; private set; }
    public string TaskName { get; private set; } = string.Empty;
    public AuditAction Action { get; private set; }
    public string ChangedBy { get; private set; } = string.Empty;
    public DateTime At { get; private set; }
    /// <summary>Lista de campos alterados (campo, valor anterior, novo valor) em JSON.</summary>
    public string Changes { get; private set; } = "[]";

    private TaskAuditEntry() { }

    public static TaskAuditEntry Create(Guid projectId, Guid taskId, string taskName, AuditAction action, string changedBy, DateTime at, string changesJson)
        => new() { ProjectId = projectId, TaskId = taskId, TaskName = taskName, Action = action, ChangedBy = changedBy, At = at, Changes = changesJson };
}
