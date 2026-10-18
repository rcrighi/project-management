using System.Text.Json;
using Kronyx.Domain.Audit;

namespace Kronyx.Application.Audit;

public record AuditEntryResponse(Guid Id, Guid TaskId, string TaskName, AuditAction Action, string ChangedBy, DateTime At, IReadOnlyList<FieldChange> Changes)
{
    public static AuditEntryResponse From(TaskAuditEntry e) => new(
        e.Id, e.TaskId, e.TaskName, e.Action, e.ChangedBy, e.At,
        JsonSerializer.Deserialize<List<FieldChange>>(e.Changes, new JsonSerializerOptions(JsonSerializerDefaults.Web)) ?? []);
}
