using Kronyx.Application.Common;
using Kronyx.Domain.Alerts;
using Kronyx.Domain.Notifications;
using Kronyx.Domain.Projects;

namespace Kronyx.Application.Notifications;

/// <param name="TaskUpdateDays">Dias úteis sem atualização para uma atividade em execução entrar no alerta; nulo desliga o acompanhamento de atividades.</param>
public record ProjectNotificationSettingsRequest(bool EmailEnabled, IReadOnlyList<NotificationCategory> Categories, int? DueSoonDays, int? StaleDays, int? TaskUpdateDays = null);

/// <param name="IsDefault">Nunca foi salva: valem os padrões.</param>
/// <param name="DefaultDueSoonDays">Padrão do sistema usado quando <c>DueSoonDays</c> é nulo.</param>
public record ProjectNotificationSettingsResponse(
    Guid ProjectId, string ProjectName, bool EmailEnabled, IReadOnlyList<NotificationCategory> Categories, int? DueSoonDays, int? StaleDays,
    int DefaultDueSoonDays, int DefaultStaleDays, bool IsDefault, DateTime? UpdatedAt, int? TaskUpdateDays = null, int DefaultTaskUpdateDays = TaskTrackingRules.DefaultDays, DateOnly? LastTaskUpdateReminderOn = null)
{
    public static ProjectNotificationSettingsResponse From(Project project, ProjectNotificationSettings? s) => s is null
        ? new(project.Id, project.Name, true, Enum.GetValues<NotificationCategory>(), null, null, AlertRules.DefaultDueSoonDays, AlertRules.DefaultStaleDays, true, null)
        : new(project.Id, project.Name, s.EmailEnabled, s.EnabledCategories, s.DueSoonDays, s.StaleDays, AlertRules.DefaultDueSoonDays, AlertRules.DefaultStaleDays, false, s.UpdatedAt, s.TaskUpdateDays, TaskTrackingRules.DefaultDays, s.LastTaskUpdateReminderOn);
}

public interface IProjectNotificationSettingsService
{
    Task<ProjectNotificationSettingsResponse> GetAsync(Guid projectId, CancellationToken ct = default);
    Task<ProjectNotificationSettingsResponse> SaveAsync(Guid projectId, ProjectNotificationSettingsRequest request, CancellationToken ct = default);
}

public class ProjectNotificationSettingsService(IProjectNotificationSettingsRepository settings, IProjectRepository projects, TimeProvider clock) : IProjectNotificationSettingsService
{
    public async Task<ProjectNotificationSettingsResponse> GetAsync(Guid projectId, CancellationToken ct = default)
    {
        var project = await FindProjectAsync(projectId, ct);
        return ProjectNotificationSettingsResponse.From(project, await settings.GetAsync(projectId, ct));
    }

    public async Task<ProjectNotificationSettingsResponse> SaveAsync(Guid projectId, ProjectNotificationSettingsRequest r, CancellationToken ct = default)
    {
        var project = await FindProjectAsync(projectId, ct);
        var now = clock.GetUtcNow().UtcDateTime;
        var current = await settings.GetAsync(projectId, ct);
        if (current is null)
        {
            current = ProjectNotificationSettings.Create(projectId, r.EmailEnabled, r.Categories ?? [], r.DueSoonDays, r.StaleDays, now, r.TaskUpdateDays);
            await settings.AddAsync(current, ct);
        }
        else current.Update(r.EmailEnabled, r.Categories ?? [], r.DueSoonDays, r.StaleDays, now, r.TaskUpdateDays);
        await settings.SaveChangesAsync(ct);
        return ProjectNotificationSettingsResponse.From(project, current);
    }

    private async Task<Project> FindProjectAsync(Guid projectId, CancellationToken ct)
        => await projects.GetByIdAsync(projectId, ct) ?? throw new NotFoundException("Projeto não encontrado.");
}
