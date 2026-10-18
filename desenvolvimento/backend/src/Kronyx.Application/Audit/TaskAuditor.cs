using System.Text.Json;
using Kronyx.Domain.Audit;
using Kronyx.Domain.Boards;
using Kronyx.Domain.Schedules;

namespace Kronyx.Application.Audit;

public record FieldChange(string Field, string? From, string? To);

/// <summary>Retrato dos campos auditáveis de uma tarefa num instante.</summary>
public record TaskState(string Name, int Duration, string Start, string Finish, int Percent, string Status, string Resources, string Notes, string Predecessors, int Level, int Row);

/// <summary>Compara o cronograma antes e depois de uma operação e gera as linhas de auditoria.</summary>
public static class TaskAuditor
{
    public static Dictionary<Guid, TaskState> Snapshot(Schedule schedule, Board board)
    {
        var rows = schedule.Tasks.Select((t, i) => (t.Id, Row: i + 1)).ToDictionary(x => x.Id, x => x.Row);
        return schedule.Tasks.ToDictionary(t => t.Id, t => new TaskState(
            t.Name, t.DurationDays, t.Start.ToString("yyyy-MM-dd"), t.Finish.ToString("yyyy-MM-dd"), t.PercentComplete,
            StatusLabel(t, board), t.ResourceNames, t.Notes,
            string.Join(", ", t.Dependencies.Where(d => rows.ContainsKey(d.PredecessorId)).Select(d => $"#{rows[d.PredecessorId]} ({d.Type}{(d.LagDays == 0 ? "" : $" {d.LagDays:+0;-0}d")})")),
            t.Level, rows[t.Id]));
    }

    private static string StatusLabel(ScheduleTask t, Board board)
        => t.ColumnId is { } id && board.Find(id) is { } col ? col.Name : t.Status.ToString();

    public static List<TaskAuditEntry> Diff(
        Guid projectId, IReadOnlyDictionary<Guid, TaskState> before, IReadOnlyDictionary<Guid, TaskState> after,
        Guid? target, AuditAction action, string user, DateTime now)
    {
        var entries = new List<TaskAuditEntry>();
        TaskAuditEntry Entry(Guid id, string name, AuditAction a, IEnumerable<FieldChange> changes)
            => TaskAuditEntry.Create(projectId, id, name, a, user, now, JsonSerializer.Serialize(changes, new JsonSerializerOptions(JsonSerializerDefaults.Web)));

        foreach (var (id, s) in after)
        {
            if (!before.TryGetValue(id, out var old))
            {
                entries.Add(Entry(id, s.Name, AuditAction.Created, Summary(null, s)));
                continue;
            }
            var isTarget = id == target;
            var changes = Compare(old, s, includeStructure: isTarget);
            if (changes.Count == 0) continue;
            entries.Add(Entry(id, s.Name, isTarget ? action : AuditAction.Recalculated, changes));
        }
        foreach (var (id, s) in before.Where(b => !after.ContainsKey(b.Key)))
            entries.Add(Entry(id, s.Name, AuditAction.Deleted, Summary(s, null)));
        return entries;
    }

    private static List<FieldChange> Summary(TaskState? from, TaskState? to)
    {
        var s = (from ?? to)!;
        var list = new List<FieldChange> { new("name", from?.Name, to?.Name) };
        list.Add(new("start", from?.Start, to?.Start));
        list.Add(new("finish", from?.Finish, to?.Finish));
        list.Add(new("durationDays", from?.Duration.ToString(), to?.Duration.ToString()));
        if (s.Resources.Length > 0) list.Add(new("resourceNames", from?.Resources, to?.Resources));
        return list;
    }

    private static List<FieldChange> Compare(TaskState a, TaskState b, bool includeStructure)
    {
        var list = new List<FieldChange>();
        void Add(string field, string x, string y) { if (x != y) list.Add(new(field, x, y)); }
        Add("name", a.Name, b.Name);
        Add("status", a.Status, b.Status);
        Add("percentComplete", a.Percent.ToString(), b.Percent.ToString());
        Add("durationDays", a.Duration.ToString(), b.Duration.ToString());
        Add("start", a.Start, b.Start);
        Add("finish", a.Finish, b.Finish);
        Add("resourceNames", a.Resources, b.Resources);
        Add("notes", a.Notes, b.Notes);
        // Numeração das linhas muda quando outras tarefas entram/saem; por isso só a tarefa-alvo audita estrutura e vínculos.
        if (includeStructure)
        {
            Add("predecessors", a.Predecessors, b.Predecessors);
            Add("level", a.Level.ToString(), b.Level.ToString());
            Add("position", a.Row.ToString(), b.Row.ToString());
        }
        return list;
    }
}
