using System.Globalization;
using System.Text.Json;
using Kronyx.Application.Audit;
using Kronyx.Domain.Audit;
using Kronyx.Domain.Notifications;

namespace Kronyx.Application.Notifications;

/// <summary>Monta as notificações a partir do que mudou (auditoria do cronograma, projeto, recursos, custos…).</summary>
public static class NotificationEvents
{
    private static readonly Dictionary<string, string> FieldLabels = new()
    {
        ["name"] = "nome", ["status"] = "estado", ["percentComplete"] = "% concluído", ["durationDays"] = "duração (dias)", ["start"] = "início",
        ["finish"] = "término", ["resourceNames"] = "responsáveis", ["notes"] = "anotações", ["predecessors"] = "predecessoras", ["level"] = "nível", ["position"] = "posição",
    };
    private static readonly HashSet<string> ScheduleFields = ["start", "finish", "durationDays", "predecessors", "level", "position"];

    /// <summary>Do histórico gerado por uma operação do cronograma saem até duas notificações: Cronograma (estrutura e prazos) e Tarefas (campos da tarefa).</summary>
    public static IReadOnlyList<ProjectNotification> FromAudit(Guid projectId, IReadOnlyList<TaskAuditEntry> entries, string actor)
    {
        if (entries.Count == 0) return [];
        var schedule = new List<string>();
        var tasks = new List<string>();
        var target = entries.FirstOrDefault(e => e.Action != AuditAction.Recalculated) ?? entries[0];

        foreach (var e in entries)
        {
            var suffix = e.Action == AuditAction.Recalculated ? " (recálculo automático)" : string.Empty;
            switch (e.Action)
            {
                case AuditAction.Created: schedule.Add($"Nova tarefa \"{e.TaskName}\""); continue;
                case AuditAction.Deleted: schedule.Add($"Tarefa \"{e.TaskName}\" excluída"); continue;
                case AuditAction.Moved: schedule.Add($"Tarefa \"{e.TaskName}\" movida"); continue;
                case AuditAction.Indented: schedule.Add($"Tarefa \"{e.TaskName}\" recuada (virou subtarefa)"); continue;
                case AuditAction.Outdented: schedule.Add($"Tarefa \"{e.TaskName}\" avançada (subiu um nível)"); continue;
            }
            var changes = Parse(e.Changes);
            var sched = changes.Where(c => ScheduleFields.Contains(c.Field)).Select(Describe).ToList();
            var other = changes.Where(c => !ScheduleFields.Contains(c.Field)).Select(Describe).ToList();
            if (sched.Count > 0) schedule.Add($"\"{e.TaskName}\": {string.Join("; ", sched)}{suffix}");
            if (other.Count > 0) tasks.Add($"\"{e.TaskName}\": {string.Join("; ", other)}{suffix}");
        }

        var result = new List<ProjectNotification>();
        if (schedule.Count > 0)
        {
            var title = target.Action switch
            {
                AuditAction.Created => "Nova tarefa no cronograma",
                AuditAction.Deleted => "Tarefa excluída do cronograma",
                AuditAction.Moved => "Tarefa movida no cronograma",
                AuditAction.Indented or AuditAction.Outdented => "Hierarquia do cronograma alterada",
                _ => "Prazos do cronograma alterados",
            };
            result.Add(new(projectId, NotificationCategory.Schedule, title, schedule, actor));
        }
        if (tasks.Count > 0)
            result.Add(new(projectId, NotificationCategory.Tasks, target.Action == AuditAction.StatusChanged ? $"Estado da tarefa alterado: {target.TaskName}" : $"Tarefa atualizada: {target.TaskName}", tasks, actor));
        return result;
    }

    public static ProjectNotification Of(Guid projectId, NotificationCategory category, string title, string actor, params string[] lines)
        => new(projectId, category, title, lines, actor);

    private static List<FieldChange> Parse(string json)
    {
        try { return JsonSerializer.Deserialize<List<FieldChange>>(json, new JsonSerializerOptions(JsonSerializerDefaults.Web)) ?? []; }
        catch (JsonException) { return []; }
    }

    private static string Describe(FieldChange c)
    {
        var label = FieldLabels.GetValueOrDefault(c.Field, c.Field);
        return $"{label} {Show(c.From)} → {Show(c.To)}";
    }

    private static string Show(string? v)
        => string.IsNullOrEmpty(v) ? "(vazio)"
            : DateTime.TryParseExact(v, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var d) ? d.ToString("dd/MM/yyyy", CultureInfo.InvariantCulture)
            : v.Length > 80 ? v[..80] + "…" : v;

    public static string Clip(string text, int max = 200)
    {
        var flat = text.Replace('\r', ' ').Replace('\n', ' ').Trim();
        return flat.Length > max ? flat[..max] + "…" : flat;
    }
}
