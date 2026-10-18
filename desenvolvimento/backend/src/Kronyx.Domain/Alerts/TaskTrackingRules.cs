using System.Text.Json;
using Kronyx.Domain.Audit;
using Kronyx.Domain.Projects;
using Kronyx.Domain.Schedules;

namespace Kronyx.Domain.Alerts;

/// <summary>Última atualização de acompanhamento de cada tarefa e o dia em que cada uma foi criada (quando conhecido).</summary>
public record TaskTrackingHistory(IReadOnlyDictionary<Guid, DateOnly> LastUpdate, IReadOnlyDictionary<Guid, DateOnly> CreatedOn)
{
    public static readonly TaskTrackingHistory Empty = new(new Dictionary<Guid, DateOnly>(), new Dictionary<Guid, DateOnly>());
}

/// <summary>
/// Acompanhamento das atividades: toda atividade que já deveria estar em execução precisa de atualização regular — evolução do andamento ou,
/// quando não houve evolução, uma anotação com o motivo ou um impedimento (impacto) registrado. Pura: recebe os dados e a data de hoje.
/// </summary>
public static class TaskTrackingRules
{
    public const int DefaultDays = 1;
    public const int MinDays = 1;
    public const int MaxDays = 30;

    /// <summary>Campos da tarefa que contam como acompanhamento: andamento, estado e anotações. Nome, datas e duração são ajustes de planejamento.</summary>
    private static readonly string[] TrackingFields = ["percentComplete", "status", "notes"];

    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    /// <summary>A alteração registrada na auditoria é uma atualização de acompanhamento?</summary>
    public static bool CountsAsUpdate(AuditAction action, string changesJson) => action switch
    {
        AuditAction.StatusChanged or AuditAction.CommentAdded or AuditAction.CommentEdited
            or AuditAction.ImpactAdded or AuditAction.ImpactEdited or AuditAction.ImpactResolved or AuditAction.ImpactReopened => true,
        AuditAction.Updated => ChangesTracking(changesJson),
        _ => false, // criação, estrutura, exclusões e recálculos automáticos não são acompanhamento
    };

    private static bool ChangesTracking(string changesJson)
    {
        try
        {
            using var doc = JsonDocument.Parse(changesJson, new JsonDocumentOptions { AllowTrailingCommas = true });
            return doc.RootElement.ValueKind == JsonValueKind.Array
                && doc.RootElement.EnumerateArray().Any(c => c.TryGetProperty("field", out var f) && f.ValueKind == JsonValueKind.String && TrackingFields.Contains(f.GetString()));
        }
        catch (JsonException) { return false; }
    }

    /// <summary>Dias úteis (segunda a sexta) depois de <paramref name="from"/> até <paramref name="to"/>, inclusive.</summary>
    public static int WorkdaysBetween(DateOnly from, DateOnly to)
    {
        var count = 0;
        for (var d = from.AddDays(1); d <= to; d = d.AddDays(1))
            if (WorkCalendar.IsWorkday(d)) count++;
        return count;
    }

    /// <summary>
    /// Atividades que deveriam ter atualização e não têm. Entra quem já passou da data de início, não está concluída e está há
    /// <paramref name="days"/> dias úteis ou mais sem atualização, contados a partir do que for mais recente entre o início previsto,
    /// a criação da tarefa e a última atualização. <paramref name="tasks"/> deve estar na ordem do cronograma (fases são ignoradas).
    /// </summary>
    public static IEnumerable<DeadlineAlert> ForTasks(Project project, IReadOnlyList<ScheduleTask> tasks, TaskTrackingHistory history, DateOnly today, int days)
    {
        if (!AlertRules.IsMonitored(project)) yield break;
        foreach (var (task, _) in Pending(tasks, history, today))
        {
            var idle = IdleWorkdays(task, history, today);
            if (idle >= days)
                yield return new DeadlineAlert(AlertKind.TaskNoUpdate, project.Id, project.Name, task.Id, task.Name, task.Finish, idle);
        }
    }

    /// <summary>Atividades que precisam de acompanhamento hoje (em execução, não concluídas), na ordem do cronograma.</summary>
    public static IEnumerable<(ScheduleTask Task, int Row)> Pending(IReadOnlyList<ScheduleTask> tasks, TaskTrackingHistory history, DateOnly today)
    {
        for (var i = 0; i < tasks.Count; i++)
        {
            var t = tasks[i];
            var summary = i + 1 < tasks.Count && tasks[i + 1].Level > t.Level;
            if (summary || t.Status == BoardStatus.Closed || t.PercentComplete >= 100 || t.Start > today) continue;
            yield return (t, i + 1);
        }
    }

    public static DateOnly Reference(ScheduleTask task, TaskTrackingHistory history)
    {
        var reference = task.Start;
        if (history.CreatedOn.TryGetValue(task.Id, out var created) && created > reference) reference = created;
        if (history.LastUpdate.TryGetValue(task.Id, out var last) && last > reference) reference = last;
        return reference;
    }

    public static int IdleWorkdays(ScheduleTask task, TaskTrackingHistory history, DateOnly today) => WorkdaysBetween(Reference(task, history), today);
}
