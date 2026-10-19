using System.Text.Json;
using Kronyx.Domain.Audit;
using Kronyx.Domain.Comments;
using Kronyx.Domain.Impacts;

namespace Kronyx.Application.Audit;

/// <summary>Monta as linhas de auditoria dos registros do diário e dos impactos de uma tarefa.</summary>
public static class AuditTrail
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    private static TaskAuditEntry Entry(Guid projectId, Guid taskId, string taskName, AuditAction action, string user, DateTime now, IEnumerable<FieldChange> changes)
        => TaskAuditEntry.Create(projectId, taskId, taskName, action, user, now, JsonSerializer.Serialize(changes, Json));

    // ---- diário ----
    private static FieldChange[] Fields(TaskComment c) => [new("comment.kind", null, c.Kind.ToString()), new("comment.content", null, c.Content), new("comment.occurredOn", null, c.OccurredOn.ToString("yyyy-MM-dd"))];

    public static TaskAuditEntry CommentAdded(TaskComment c, string taskName, string user, DateTime now)
        => Entry(c.ProjectId, c.TaskId, taskName, AuditAction.CommentAdded, user, now, Fields(c));

    public static TaskAuditEntry CommentRemoved(TaskComment c, string taskName, string user, DateTime now)
        => Entry(c.ProjectId, c.TaskId, taskName, AuditAction.CommentRemoved, user, now, Fields(c).Select(f => f with { From = f.To, To = null }));

    public static TaskAuditEntry? CommentEdited(TaskComment before, TaskComment after, string taskName, string user, DateTime now)
    {
        var changes = new List<FieldChange>();
        void Add(string field, string x, string y) { if (x != y) changes.Add(new(field, x, y)); }
        Add("comment.kind", before.Kind.ToString(), after.Kind.ToString());
        Add("comment.content", before.Content, after.Content);
        Add("comment.occurredOn", before.OccurredOn.ToString("yyyy-MM-dd"), after.OccurredOn.ToString("yyyy-MM-dd"));
        return changes.Count == 0 ? null : Entry(after.ProjectId, after.TaskId, taskName, AuditAction.CommentEdited, user, now, changes);
    }

    // ---- impactos ----
    private static FieldChange[] Fields(TaskImpact i) => [
        new("impact.category", null, i.Category.ToString()), new("impact.reason", null, i.Reason ?? string.Empty), new("impact.severity", null, i.Severity.ToString()),
        new("impact.description", null, i.Description), new("impact.delayDays", null, i.DelayDays.ToString())];

    public static TaskAuditEntry ImpactAdded(TaskImpact i, string taskName, string user, DateTime now)
        => Entry(i.ProjectId, i.TaskId, taskName, AuditAction.ImpactAdded, user, now, Fields(i));

    public static TaskAuditEntry ImpactRemoved(TaskImpact i, string taskName, string user, DateTime now)
        => Entry(i.ProjectId, i.TaskId, taskName, AuditAction.ImpactRemoved, user, now, Fields(i).Select(f => f with { From = f.To, To = null }));

    public static TaskAuditEntry? ImpactEdited(TaskImpact before, TaskImpact after, string taskName, string user, DateTime now)
    {
        var changes = new List<FieldChange>();
        void Add(string field, string x, string y) { if (x != y) changes.Add(new(field, x, y)); }
        Add("impact.category", before.Category.ToString(), after.Category.ToString());
        Add("impact.reason", before.Reason ?? string.Empty, after.Reason ?? string.Empty);
        Add("impact.severity", before.Severity.ToString(), after.Severity.ToString());
        Add("impact.description", before.Description, after.Description);
        Add("impact.delayDays", before.DelayDays.ToString(), after.DelayDays.ToString());
        Add("impact.resolved", before.Resolved.ToString().ToLowerInvariant(), after.Resolved.ToString().ToLowerInvariant());
        if (changes.Count == 0) return null;
        var action = before.Resolved == after.Resolved ? AuditAction.ImpactEdited : after.Resolved ? AuditAction.ImpactResolved : AuditAction.ImpactReopened;
        return Entry(after.ProjectId, after.TaskId, taskName, action, user, now, changes);
    }

    /// <summary>Cópia dos campos editáveis, tirada antes da edição para permitir a comparação.</summary>
    public static TaskComment Copy(TaskComment c) => TaskComment.Create(c.ProjectId, c.TaskId, c.Kind, c.Content, c.OccurredOn, c.CreatedBy);

    public static TaskImpact Copy(TaskImpact i)
    {
        var copy = TaskImpact.Create(i.ProjectId, i.TaskId, i.Category, i.Severity, i.Description, i.DelayDays, i.CreatedBy, i.Reason);
        copy.SetResolved(i.Resolved, DateTime.UtcNow);
        return copy;
    }
}
