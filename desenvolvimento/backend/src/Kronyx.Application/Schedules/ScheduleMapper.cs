using Kronyx.Domain.Boards;
using Kronyx.Domain.Impacts;
using Kronyx.Domain.Projects;
using Kronyx.Domain.Schedules;

namespace Kronyx.Application.Schedules;

internal static class ScheduleMapper
{
    public static ScheduleResponse ToResponse(Project project, Schedule schedule, Board board, IReadOnlyList<TaskImpact> impacts)
    {
        var impactsByTask = impacts.ToLookup(i => i.TaskId);
        var tasks = schedule.Tasks;
        var rows = tasks.Select((t, i) => (t, row: i + 1)).ToDictionary(x => x.t.Id, x => x.row);

        var critical = schedule.CriticalPath();
        var counters = new int[ScheduleTask.MaxLevel + 2];
        var items = new List<ScheduleTaskResponse>(tasks.Count);
        for (var i = 0; i < tasks.Count; i++)
        {
            var t = tasks[i];
            counters[t.Level]++;
            Array.Clear(counters, t.Level + 1, counters.Length - t.Level - 1);
            var wbs = string.Join('.', counters.Take(t.Level + 1));
            var summary = schedule.IsSummary(i);
            items.Add(new ScheduleTaskResponse(
                t.Id, i + 1, wbs, t.Level, t.Name, t.DurationDays, t.Start, t.Finish, t.PercentComplete,
                t.ResourceNames, t.Notes, summary, !summary && t.DurationDays == 0, t.Status,
                summary ? null : board.ColumnFor(t).Id,
                t.Dependencies.Where(d => rows.ContainsKey(d.PredecessorId))
                    .Select(d => new DependencyResponse(d.PredecessorId, rows[d.PredecessorId], d.Type, d.LagDays)).ToList(),
                impactsByTask[t.Id].OrderBy(x => x.Resolved).ThenBy(x => x.CreatedAt).Select(ToResponse).ToList(), t.PlannedStart,
                t.BaselineStart, t.BaselineFinish, critical[t.Id].SlackDays, critical[t.Id].IsCritical));
        }

        var roots = items.Where(x => x.Level == 0).ToList();
        var start = items.Count > 0 ? items.Min(x => x.Start) : (DateOnly?)null;
        var finish = items.Count > 0 ? items.Max(x => x.Finish) : (DateOnly?)null;
        var weight = roots.Sum(x => x.DurationDays);
        var percent = roots.Count == 0 ? 0
            : weight == 0 ? (int)Math.Round(roots.Average(x => x.PercentComplete))
            : (int)Math.Round(roots.Sum(x => (double)x.DurationDays * x.PercentComplete) / weight);
        var columns = board.Columns.Select(c => new BoardColumnResponse(c.Id, c.Name, c.Color, c.Category, c.WipLimit, c.Position)).ToList();
        return new ScheduleResponse(project.Id, project.Name, start, finish, percent, items, columns, schedule.HasBaseline);
    }

    public static ImpactResponse ToResponse(TaskImpact i)
        => new(i.Id, i.TaskId, i.Category, i.Severity, i.Description, i.DelayDays, i.Resolved, i.CreatedAt, i.ResolvedAt, i.CreatedBy, i.Reason);
}
