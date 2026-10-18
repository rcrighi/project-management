using Kronyx.Application.Common;
using Kronyx.Domain.Alerts;
using Kronyx.Domain.Projects;

namespace Kronyx.Application.Alerts;

public class AlertService(IAlertRepository alerts, IProjectRepository projects, Domain.Notifications.IProjectNotificationSettingsRepository projectSettings, TimeProvider clock) : IAlertService
{
    /// <summary>Quanto do histórico é lido: com o limite máximo (30 dias úteis ≈ 42 dias corridos) sobra margem.</summary>
    public const int TrackingWindowDays = 90;

    public async Task<AlertsResponse> GetAsync(Guid? projectId, int? dueSoonDays, int? staleDays, CancellationToken ct = default)
    {
        if (projectId is { } id && await projects.GetByIdAsync(id, ct) is null) throw new NotFoundException("Projeto não encontrado.");

        var soon = AlertRules.ClampDueSoon(dueSoonDays);
        var stale = AlertRules.ClampStale(staleDays);
        var today = DateOnly.FromDateTime(clock.GetUtcNow().UtcDateTime);

        var monitored = (await alerts.ListActivityAsync(projectId, ct)).Where(a => AlertRules.IsMonitored(a.Project)).ToList();
        var tasks = await alerts.ListTasksAsync(monitored.Select(a => a.Project.Id).ToList(), ct);

        // Cada projeto pode ter seus próprios limites (Configuração de notificação); sem ele valem os da consulta.
        var overrides = await projectSettings.ListAsync(monitored.Select(a => a.Project.Id).ToList(), ct);
        var found = new List<DeadlineAlert>();
        foreach (var activity in monitored)
        {
            if (tasks.TryGetValue(activity.Project.Id, out var list))
                found.AddRange(AlertRules.ForTasks(activity.Project, list, today, overrides.GetValueOrDefault(activity.Project.Id)?.DueSoonDays ?? soon));
            if (AlertRules.ForStaleness(activity, today, overrides.GetValueOrDefault(activity.Project.Id)?.StaleDays ?? stale) is { } idle) found.Add(idle);
        }

        // Atividades sem atualização de acompanhamento: só nos projetos que ligaram essa regra na Configuração de notificação.
        var tracked = monitored.Where(a => overrides.GetValueOrDefault(a.Project.Id)?.TaskUpdateDays is not null).ToList();
        if (tracked.Count > 0)
        {
            var history = await alerts.ListTrackingAsync(tracked.Select(a => a.Project.Id).ToList(), today.AddDays(-TrackingWindowDays), ct);
            foreach (var activity in tracked.Where(a => tasks.ContainsKey(a.Project.Id)))
                found.AddRange(TaskTrackingRules.ForTasks(activity.Project, tasks[activity.Project.Id], history, today, overrides[activity.Project.Id].TaskUpdateDays!.Value));
        }

        var items = AlertRules.Order(found).Select(AlertResponse.From).ToList();
        return new AlertsResponse(items,
            items.Count(a => a.Kind == AlertKind.TaskOverdue), items.Count(a => a.Kind == AlertKind.TaskDueSoon), items.Count(a => a.Kind == AlertKind.ProjectStale),
            soon, stale, items.Count(a => a.Kind == AlertKind.TaskNoUpdate));
    }
}
