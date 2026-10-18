using Kronyx.Domain.Alerts;
using Kronyx.Domain.Audit;
using Kronyx.Domain.Schedules;
using Kronyx.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Kronyx.Infrastructure.Alerts;

public class AlertRepository(AppDbContext db) : IAlertRepository
{
    public async Task<IReadOnlyList<ProjectActivity>> ListActivityAsync(Guid? projectId, CancellationToken ct = default)
    {
        var projects = db.Projects.AsNoTracking();
        if (projectId is { } id) projects = projects.Where(p => p.Id == id);

        var list = await projects.ToListAsync(ct);
        var ids = list.Select(p => p.Id).ToList();
        var lastAudit = await db.TaskAudit.AsNoTracking().Where(e => ids.Contains(e.ProjectId))
            .GroupBy(e => e.ProjectId).Select(g => new { ProjectId = g.Key, At = g.Max(e => e.At) }).ToDictionaryAsync(x => x.ProjectId, x => x.At, ct);

        return list.Select(p => new ProjectActivity(p, lastAudit.TryGetValue(p.Id, out var at) && at > p.CreatedAt ? at : p.CreatedAt)).ToList();
    }

    public async Task<IReadOnlyDictionary<Guid, IReadOnlyList<ScheduleTask>>> ListTasksAsync(IReadOnlyCollection<Guid> projectIds, CancellationToken ct = default)
    {
        var tasks = await db.ScheduleTasks.AsNoTracking().Where(t => projectIds.Contains(t.ProjectId)).OrderBy(t => t.Position).ToListAsync(ct);
        return tasks.GroupBy(t => t.ProjectId).ToDictionary(g => g.Key, g => (IReadOnlyList<ScheduleTask>)g.ToList());
    }

    public async Task<TaskTrackingHistory> ListTrackingAsync(IReadOnlyCollection<Guid> projectIds, DateOnly since, CancellationToken ct = default)
    {
        if (projectIds.Count == 0) return TaskTrackingHistory.Empty;
        var from = since.ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc);
        // Só as ações que podem ser acompanhamento (ou criação); recálculos automáticos e mudanças de estrutura ficam de fora.
        AuditAction[] relevant = [AuditAction.Created, AuditAction.Updated, AuditAction.StatusChanged, AuditAction.CommentAdded, AuditAction.CommentEdited,
            AuditAction.ImpactAdded, AuditAction.ImpactEdited, AuditAction.ImpactResolved, AuditAction.ImpactReopened];
        var entries = await db.TaskAudit.AsNoTracking()
            .Where(e => projectIds.Contains(e.ProjectId) && e.At >= from && relevant.Contains(e.Action))
            .Select(e => new { e.TaskId, e.Action, e.At, e.Changes }).ToListAsync(ct);

        var last = new Dictionary<Guid, DateOnly>();
        var created = new Dictionary<Guid, DateOnly>();
        foreach (var e in entries)
        {
            var day = DateOnly.FromDateTime(e.At);
            if (e.Action == AuditAction.Created) { if (!created.TryGetValue(e.TaskId, out var c) || day < c) created[e.TaskId] = day; continue; }
            if (!TaskTrackingRules.CountsAsUpdate(e.Action, e.Changes)) continue;
            if (!last.TryGetValue(e.TaskId, out var l) || day > l) last[e.TaskId] = day;
        }
        return new TaskTrackingHistory(last, created);
    }
}
