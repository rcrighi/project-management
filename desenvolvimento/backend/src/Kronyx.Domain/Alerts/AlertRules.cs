using Kronyx.Domain.Projects;
using Kronyx.Domain.Schedules;

namespace Kronyx.Domain.Alerts;

/// <summary>Última atividade conhecida de um projeto: alteração de tarefa, diário ou impacto (cai para a criação do projeto).</summary>
public record ProjectActivity(Project Project, DateTime LastActivity);

/// <summary>Regras dos alertas de prazo. Pura: recebe os dados e a data de hoje, sem acessar banco nem relógio.</summary>
public static class AlertRules
{
    public const int DefaultDueSoonDays = 3;
    public const int MaxDueSoonDays = 30;
    public const int DefaultStaleDays = 7;
    public const int MaxStaleDays = 365;

    public static int ClampDueSoon(int? days) => Math.Clamp(days ?? DefaultDueSoonDays, 0, MaxDueSoonDays);
    public static int ClampStale(int? days) => Math.Clamp(days ?? DefaultStaleDays, 1, MaxStaleDays);

    /// <summary>Projetos concluídos ou em espera não geram alertas.</summary>
    public static bool IsMonitored(Project p) => p.Status is ProjectStatus.Planned or ProjectStatus.InProgress;

    /// <summary>
    /// Alertas de tarefa de um projeto. <paramref name="tasks"/> deve estar na ordem do cronograma: tarefas-resumo
    /// (a próxima tarefa é mais aninhada) são ignoradas, pois seus prazos são calculados das subtarefas.
    /// </summary>
    public static IEnumerable<DeadlineAlert> ForTasks(Project project, IReadOnlyList<ScheduleTask> tasks, DateOnly today, int dueSoonDays)
    {
        if (!IsMonitored(project)) yield break;
        var limit = today.AddDays(dueSoonDays);
        for (var i = 0; i < tasks.Count; i++)
        {
            var t = tasks[i];
            var summary = i + 1 < tasks.Count && tasks[i + 1].Level > t.Level;
            if (summary || t.Status == BoardStatus.Closed || t.PercentComplete >= 100) continue;

            if (t.Finish < today)
                yield return new DeadlineAlert(AlertKind.TaskOverdue, project.Id, project.Name, t.Id, t.Name, t.Finish, today.DayNumber - t.Finish.DayNumber);
            else if (t.Finish <= limit)
                yield return new DeadlineAlert(AlertKind.TaskDueSoon, project.Id, project.Name, t.Id, t.Name, t.Finish, t.Finish.DayNumber - today.DayNumber);
        }
    }

    /// <summary>Alerta de projeto em andamento parado há pelo menos <paramref name="staleDays"/> dias.</summary>
    public static DeadlineAlert? ForStaleness(ProjectActivity activity, DateOnly today, int staleDays)
    {
        if (activity.Project.Status != ProjectStatus.InProgress) return null;
        var idle = today.DayNumber - DateOnly.FromDateTime(activity.LastActivity).DayNumber;
        return idle >= staleDays
            ? new DeadlineAlert(AlertKind.ProjectStale, activity.Project.Id, activity.Project.Name, null, null, null, idle)
            : null;
    }

    /// <summary>Mais urgente primeiro: atrasadas (maior atraso antes), a vencer (mais próximas antes), projetos parados (mais tempo antes).</summary>
    public static IReadOnlyList<DeadlineAlert> Order(IEnumerable<DeadlineAlert> alerts)
        => alerts.OrderBy(a => a.Kind)
            .ThenBy(a => a.Kind == AlertKind.TaskDueSoon ? a.Days : -a.Days)
            .ThenBy(a => a.ProjectName, StringComparer.CurrentCultureIgnoreCase)
            .ThenBy(a => a.TaskName, StringComparer.CurrentCultureIgnoreCase)
            .ToList();
}
