using Kronyx.Application.Audit;
using Kronyx.Application.Common;
using Kronyx.Application.Notifications;
using Kronyx.Application.Schedules;
using Kronyx.Domain.Audit;
using Kronyx.Domain.Common;
using Kronyx.Domain.Impacts;
using Kronyx.Domain.Notifications;
using Kronyx.Domain.Schedules;

namespace Kronyx.Application.Impacts;

public class ImpactService(IImpactRepository impacts, IScheduleRepository schedules, IScheduleService scheduleService, IAuditRepository audit, INotificationPublisher notifier, ICurrentUser user, TimeProvider clock) : IImpactService
{
    public async Task<ScheduleResponse> AddAsync(Guid projectId, Guid taskId, ImpactRequest request, string author, CancellationToken ct = default)
    {
        // Garante que o projeto existe e que a tarefa é uma atividade (não um resumo) deste projeto.
        var schedule = new Schedule(projectId, await schedules.GetTasksAsync(projectId, ct));
        if (schedule.Tasks.All(t => t.Id != taskId))
        {
            _ = await scheduleService.GetAsync(projectId, ct); // 404 se o projeto não existe
            throw new NotFoundException("Tarefa não encontrada neste cronograma.");
        }
        if (schedule.IsSummary(schedule.Tasks.First(t => t.Id == taskId)))
            throw new DomainException("Impactos são registrados nas atividades, não nas tarefas-resumo.");

        var impact = TaskImpact.Create(projectId, taskId, request.Category, request.Severity, request.Description, request.DelayDays, author, request.Reason);
        await impacts.AddAsync(impact, ct);
        await audit.AddRangeAsync([AuditTrail.ImpactAdded(impact, schedule.Tasks.First(t => t.Id == taskId).Name, author, Now())], ct);
        await impacts.SaveChangesAsync(ct);
        var taskName = schedule.Tasks.First(t => t.Id == taskId).Name;
        notifier.Publish(NotificationEvents.Of(projectId, NotificationCategory.Impacts, $"Impacto registrado: {taskName}", user.Login,
            $"Tarefa \"{taskName}\": {impact.Category} · severidade {impact.Severity} · +{impact.DelayDays} dia(s) — {NotificationEvents.Clip(impact.Description)}"));
        return await scheduleService.GetAsync(projectId, ct);
    }

    public async Task<ScheduleResponse> UpdateAsync(Guid projectId, Guid impactId, UpdateImpactRequest request, CancellationToken ct = default)
    {
        var impact = await FindAsync(projectId, impactId, ct);
        var before = AuditTrail.Copy(impact);
        impact.Edit(request.Category, request.Severity, request.Description, request.DelayDays, request.Reason);
        impact.SetResolved(request.Resolved, Now());
        var name = await TaskNameAsync(projectId, impact.TaskId, ct);
        var edited = AuditTrail.ImpactEdited(before, impact, name, user.Login, Now());
        if (edited is { } entry) await audit.AddRangeAsync([entry], ct);
        await impacts.SaveChangesAsync(ct);
        if (edited is not null)
            notifier.Publish(NotificationEvents.Of(projectId, NotificationCategory.Impacts,
                before.Resolved != impact.Resolved ? $"Impacto {(impact.Resolved ? "resolvido" : "reaberto")}: {name}" : $"Impacto alterado: {name}", user.Login,
                $"Tarefa \"{name}\": {impact.Category} · severidade {impact.Severity} · +{impact.DelayDays} dia(s){(impact.Resolved ? " · resolvido" : "")} — {NotificationEvents.Clip(impact.Description)}"));
        return await scheduleService.GetAsync(projectId, ct);
    }

    public async Task<ScheduleResponse> DeleteAsync(Guid projectId, Guid impactId, CancellationToken ct = default)
    {
        var impact = await FindAsync(projectId, impactId, ct);
        impacts.Remove(impact);
        var removedName = await TaskNameAsync(projectId, impact.TaskId, ct);
        await audit.AddRangeAsync([AuditTrail.ImpactRemoved(impact, removedName, user.Login, Now())], ct);
        await impacts.SaveChangesAsync(ct);
        notifier.Publish(NotificationEvents.Of(projectId, NotificationCategory.Impacts, $"Impacto removido: {removedName}", user.Login,
            $"Tarefa \"{removedName}\": impacto de {impact.Category} removido — {NotificationEvents.Clip(impact.Description)}"));
        return await scheduleService.GetAsync(projectId, ct);
    }

    public async Task<IReadOnlyList<ImpactReasonResponse>> ListReasonsAsync(Guid projectId, CancellationToken ct = default)
        => (await impacts.ListReasonsAsync(projectId, ct)).Select(r => new ImpactReasonResponse(r.Id, r.Name)).ToList();

    public async Task<IReadOnlyList<ImpactReasonResponse>> AddReasonAsync(Guid projectId, ImpactReasonRequest request, CancellationToken ct = default)
    {
        var reason = ImpactReason.Create(projectId, request.Name);
        var existing = await impacts.ListReasonsAsync(projectId, ct);
        if (existing.Any(r => string.Equals(r.Name, reason.Name, StringComparison.OrdinalIgnoreCase)))
            throw new ConflictException("Este motivo já está cadastrado.");
        await impacts.AddReasonAsync(reason, ct);
        await impacts.SaveChangesAsync(ct);
        return await ListReasonsAsync(projectId, ct);
    }

    /// <summary>Renomeia o motivo e atualiza os impactos do projeto que o usam.</summary>
    public async Task<IReadOnlyList<ImpactReasonResponse>> UpdateReasonAsync(Guid projectId, Guid reasonId, ImpactReasonRequest request, CancellationToken ct = default)
    {
        var reason = await impacts.GetReasonAsync(projectId, reasonId, ct) ?? throw new NotFoundException("Motivo não encontrado.");
        var oldName = reason.Name;
        reason.Rename(request.Name);
        if (!string.Equals(oldName, reason.Name, StringComparison.Ordinal))
        {
            var all = await impacts.ListReasonsAsync(projectId, ct);
            if (all.Any(r => r.Id != reasonId && string.Equals(r.Name, reason.Name, StringComparison.OrdinalIgnoreCase)))
                throw new ConflictException("Este motivo já está cadastrado.");
            foreach (var i in (await impacts.ListByProjectAsync(projectId, ct)).Where(i => i.Reason == oldName)) i.RenameReason(reason.Name);
        }
        await impacts.SaveChangesAsync(ct);
        return await ListReasonsAsync(projectId, ct);
    }

    /// <summary>Remove o motivo do catálogo; impactos já registrados com ele mantêm o texto.</summary>
    public async Task<IReadOnlyList<ImpactReasonResponse>> DeleteReasonAsync(Guid projectId, Guid reasonId, CancellationToken ct = default)
    {
        var reason = await impacts.GetReasonAsync(projectId, reasonId, ct) ?? throw new NotFoundException("Motivo não encontrado.");
        impacts.RemoveReason(reason);
        await impacts.SaveChangesAsync(ct);
        return await ListReasonsAsync(projectId, ct);
    }

    private DateTime Now() => clock.GetUtcNow().UtcDateTime;

    private async Task<string> TaskNameAsync(Guid projectId, Guid taskId, CancellationToken ct)
        => (await schedules.GetTasksAsync(projectId, ct)).FirstOrDefault(t => t.Id == taskId)?.Name ?? string.Empty;

    private async Task<TaskImpact> FindAsync(Guid projectId, Guid impactId, CancellationToken ct)
        => await impacts.GetAsync(projectId, impactId, ct) ?? throw new NotFoundException("Impacto não encontrado.");
}
