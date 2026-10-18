using System.Globalization;
using Kronyx.Application.Common;
using Kronyx.Domain.Alerts;
using Kronyx.Domain.Common;
using Kronyx.Domain.Notifications;
using Kronyx.Domain.Projects;
using Kronyx.Domain.Schedules;

namespace Kronyx.Application.Notifications;

/// <summary>Atividade que deveria ter atualização de acompanhamento e não tem.</summary>
/// <param name="LastUpdate">Dia da última atualização; nulo se nunca houve (vale o início previsto).</param>
/// <param name="IdleWorkdays">Dias úteis sem atualização, contados desde o que for mais recente entre início, criação e última atualização.</param>
public record TaskUpdateItem(Guid TaskId, int RowNumber, string Name, string? Resources, DateOnly Start, DateOnly Finish, int PercentComplete, DateOnly? LastUpdate, int IdleWorkdays);

public record TaskUpdateReport(Guid ProjectId, string ProjectName, int Days, IReadOnlyList<TaskUpdateItem> Items, int InExecution);

public record TaskUpdateReminderResult(int Tasks, bool Skipped, string? SkipReason, int Recipients, int Delivered, int Failed);

public interface ITaskUpdateReminderService
{
    /// <summary>Atividades sem atualização hoje; <paramref name="days"/> nulo usa o limite configurado no projeto (ou o padrão).</summary>
    Task<TaskUpdateReport> PreviewAsync(Guid projectId, int? days, CancellationToken ct = default);
    /// <summary>Envia o lembrete agora, como teste: ignora a pausa do projeto e não conta como o lembrete do dia.</summary>
    Task<TaskUpdateReminderResult> SendNowAsync(Guid projectId, CancellationToken ct = default);
    /// <summary>Lembrete diário: uma vez por dia útil, a partir de <paramref name="sendHourUtc"/>, para cada projeto com o acompanhamento ligado.</summary>
    Task<int> RunDueAsync(DateTime nowUtc, int sendHourUtc, CancellationToken ct = default);
}

public class TaskUpdateReminderService(
    IAlertRepository alerts, IProjectRepository projects, IProjectNotificationSettingsRepository settings, NotificationDelivery delivery, TimeProvider clock) : ITaskUpdateReminderService
{
    private const int MaxLines = 30;
    public const string Actor = "Acompanhamento automático";

    private DateOnly Today() => DateOnly.FromDateTime(clock.GetUtcNow().UtcDateTime);

    public async Task<TaskUpdateReport> PreviewAsync(Guid projectId, int? days, CancellationToken ct = default)
    {
        var project = await projects.GetByIdAsync(projectId, ct) ?? throw new NotFoundException("Projeto não encontrado.");
        var current = await settings.GetAsync(projectId, ct);
        var limit = days ?? current?.TaskUpdateDays ?? TaskTrackingRules.DefaultDays;
        if (limit is < TaskTrackingRules.MinDays or > TaskTrackingRules.MaxDays)
            throw new DomainException($"Os dias úteis sem atualização devem estar entre {TaskTrackingRules.MinDays} e {TaskTrackingRules.MaxDays}.");
        return await BuildAsync(project, limit, Today(), ct);
    }

    public async Task<TaskUpdateReminderResult> SendNowAsync(Guid projectId, CancellationToken ct = default)
    {
        var project = await projects.GetByIdAsync(projectId, ct) ?? throw new NotFoundException("Projeto não encontrado.");
        var current = await settings.GetAsync(projectId, ct);
        var report = await BuildAsync(project, current?.TaskUpdateDays ?? TaskTrackingRules.DefaultDays, Today(), ct);
        if (report.Items.Count == 0) return new(0, true, "Nenhuma atividade está sem atualização agora.", 0, 0, 0);
        var result = await delivery.DeliverAsync(ToNotification(report), isTest: true, ct: ct);
        return new(report.Items.Count, result.Skipped, result.SkipReason, result.Recipients, result.Delivered, result.Failed);
    }

    public async Task<int> RunDueAsync(DateTime nowUtc, int sendHourUtc, CancellationToken ct = default)
    {
        var today = DateOnly.FromDateTime(nowUtc);
        if (nowUtc.Hour < sendHourUtc || !WorkCalendar.IsWorkday(today)) return 0;

        var sent = 0;
        foreach (var config in await settings.ListWithTaskUpdatesAsync(ct))
        {
            if (config.LastTaskUpdateReminderOn == today) continue;
            var project = await projects.GetByIdAsync(config.ProjectId, ct);
            if (project is null || !AlertRules.IsMonitored(project)) continue;

            var report = await BuildAsync(project, config.TaskUpdateDays!.Value, today, ct);
            if (report.Items.Count == 0) continue;

            var result = await delivery.DeliverAsync(ToNotification(report), ct: ct);
            if (result.Skipped) continue; // sem e-mail do sistema, pausado ou sem destinatários: tenta de novo na próxima verificação (sem repetir e-mails)
            config.MarkReminderSent(today);
            await settings.SaveChangesAsync(ct);
            sent++;
        }
        return sent;
    }

    private async Task<TaskUpdateReport> BuildAsync(Project project, int days, DateOnly today, CancellationToken ct)
    {
        var tasks = (await alerts.ListTasksAsync([project.Id], ct)).GetValueOrDefault(project.Id) ?? [];
        var history = await alerts.ListTrackingAsync([project.Id], today.AddDays(-Alerts.AlertService.TrackingWindowDays), ct);
        var pending = TaskTrackingRules.Pending(tasks, history, today).ToList();
        var items = pending
            .Select(p => (p.Task, p.Row, Idle: TaskTrackingRules.IdleWorkdays(p.Task, history, today)))
            .Where(x => x.Idle >= days)
            .OrderByDescending(x => x.Idle).ThenBy(x => x.Row)
            .Select(x => new TaskUpdateItem(x.Task.Id, x.Row, x.Task.Name, string.IsNullOrWhiteSpace(x.Task.ResourceNames) ? null : x.Task.ResourceNames, x.Task.Start, x.Task.Finish,
                x.Task.PercentComplete, history.LastUpdate.TryGetValue(x.Task.Id, out var last) ? last : null, x.Idle))
            .ToList();
        return new(project.Id, project.Name, days, items, pending.Count);
    }

    private static ProjectNotification ToNotification(TaskUpdateReport r)
    {
        static string Day(DateOnly d) => d.ToString("dd/MM", CultureInfo.InvariantCulture);
        static string Days(int n) => n == 1 ? "1 dia útil" : $"{n} dias úteis";
        var lines = r.Items.Take(MaxLines).Select(i =>
            $"#{i.RowNumber} {i.Name}{(i.Resources is null ? "" : $" ({i.Resources})")} — previsto desde {Day(i.Start)}, " +
            (i.LastUpdate is { } last ? $"última atualização em {Day(last)}, " : "nunca atualizada, ") + $"sem atualização há {Days(i.IdleWorkdays)} ({i.PercentComplete}% concluída)").ToList();
        if (r.Items.Count > MaxLines) lines.Add($"… e mais {r.Items.Count - MaxLines} atividade(s).");
        lines.Add("Registre a evolução do andamento ou, se não houve evolução, uma anotação com o motivo ou o impedimento (impacto) da atividade.");
        var title = r.Items.Count == 1 ? "1 atividade sem atualização de acompanhamento" : $"{r.Items.Count} atividades sem atualização de acompanhamento";
        return new ProjectNotification(r.ProjectId, NotificationCategory.Tasks, title, lines, Actor);
    }
}
