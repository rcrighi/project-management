using Kronyx.Domain.Alerts;
using Kronyx.Domain.Projects;
using Kronyx.Domain.Schedules;

namespace Kronyx.Tests.Domain;

public class AlertRulesTests
{
    // 2026-10-21 é uma quarta-feira.
    private static readonly DateOnly Today = new(2026, 10, 21);
    private static DateOnly D(int day) => new(2026, 10, day);

    private static Project NewProject(ProjectStatus status = ProjectStatus.InProgress)
        => Project.Create("Portal", ProjectType.Web, "1.0", status, null);

    /// <summary>Tarefas folha de 1 dia que terminam nas datas pedidas (todas em dias úteis).</summary>
    private static IReadOnlyList<ScheduleTask> Tasks(params (string Name, DateOnly Start)[] items)
    {
        var s = new Schedule(Guid.NewGuid(), []);
        foreach (var (name, start) in items)
        {
            var t = s.AddTask(s.Tasks.LastOrDefault()?.Id, name, 1, start);
            s.UpdateTask(t.Id, new TaskEdit(name, 1, start, 0, null, null, []));
        }
        return s.Tasks;
    }

    private static List<DeadlineAlert> For(Project p, IReadOnlyList<ScheduleTask> tasks, int soon = 3) => AlertRules.ForTasks(p, tasks, Today, soon).ToList();

    [Fact]
    public void Task_FinishedBeforeToday_IsOverdue_WithDaysLate()
    {
        var alerts = For(NewProject(), Tasks(("Atrasada", D(19)))); // termina segunda 19 → 2 dias de atraso
        var a = Assert.Single(alerts);
        Assert.Equal((AlertKind.TaskOverdue, "Atrasada", 2), (a.Kind, a.TaskName, a.Days));
        Assert.Equal(D(19), a.Finish);
    }

    [Fact]
    public void Task_FinishingTodayOrInsideWindow_IsDueSoon_AndOutsideIsIgnored()
    {
        var alerts = For(NewProject(), Tasks(("Hoje", D(21)), ("Em 2 dias", D(23)), ("Longe", D(28))));
        Assert.Equal([("Hoje", 0), ("Em 2 dias", 2)], alerts.Select(a => (a.TaskName!, a.Days)));
        Assert.All(alerts, a => Assert.Equal(AlertKind.TaskDueSoon, a.Kind));
    }

    [Fact]
    public void DueSoonWindow_Zero_OnlyAlertsTasksFinishingToday()
    {
        var alerts = For(NewProject(), Tasks(("Hoje", D(21)), ("Amanhã", D(22))), soon: 0);
        Assert.Equal("Hoje", Assert.Single(alerts).TaskName);
    }

    [Fact]
    public void CompletedTasks_NeverAlert()
    {
        var s = new Schedule(Guid.NewGuid(), []);
        var t = s.AddTask(null, "Pronta", 1, D(19));
        s.UpdateTask(t.Id, new TaskEdit("Pronta", 1, D(19), 100, null, null, []));
        Assert.Empty(For(NewProject(), s.Tasks));
    }

    [Fact]
    public void SummaryTasks_AreIgnored_OnlyLeavesAlert()
    {
        var s = new Schedule(Guid.NewGuid(), []);
        var parent = s.AddTask(null, "Fase", 1, D(19));
        var child = s.AddTask(parent.Id, "Subtarefa", 1, D(19));
        s.Indent(child.Id);

        var alerts = For(NewProject(), s.Tasks);
        Assert.Equal("Subtarefa", Assert.Single(alerts).TaskName);
    }

    [Theory]
    [InlineData(ProjectStatus.Completed)]
    [InlineData(ProjectStatus.OnHold)]
    public void ProjectsNotActive_DoNotAlert(ProjectStatus status)
    {
        var p = NewProject(status);
        Assert.Empty(For(p, Tasks(("Atrasada", D(19)))));
        Assert.Null(AlertRules.ForStaleness(new ProjectActivity(p, new DateTime(2026, 1, 1)), Today, 7));
    }

    [Fact]
    public void Stale_WhenIdleForAtLeastNDays_OnlyForInProgress()
    {
        var p = NewProject();
        var idle7 = AlertRules.ForStaleness(new ProjectActivity(p, new DateTime(2026, 10, 14, 23, 59, 0)), Today, 7);
        Assert.Equal((AlertKind.ProjectStale, 7), (idle7!.Kind, idle7.Days));
        Assert.Null(idle7.TaskId);

        Assert.Null(AlertRules.ForStaleness(new ProjectActivity(p, new DateTime(2026, 10, 15)), Today, 7)); // 6 dias
        Assert.Null(AlertRules.ForStaleness(new ProjectActivity(NewProject(ProjectStatus.Planned), new DateTime(2026, 1, 1)), Today, 7));
    }

    [Fact]
    public void Clamp_UsesDefaultsAndBounds()
    {
        Assert.Equal((3, 7), (AlertRules.ClampDueSoon(null), AlertRules.ClampStale(null)));
        Assert.Equal((0, 30), (AlertRules.ClampDueSoon(-5), AlertRules.ClampDueSoon(999)));
        Assert.Equal((1, 365), (AlertRules.ClampStale(0), AlertRules.ClampStale(9999)));
    }

    [Fact]
    public void Order_PutsOverdueFirst_MostLateFirst_ThenDueSoonByProximity_ThenStale()
    {
        var p = NewProject();
        DeadlineAlert A(AlertKind k, int days, string name) => new(k, p.Id, p.Name, Guid.NewGuid(), name, null, days);
        var ordered = AlertRules.Order([
            A(AlertKind.ProjectStale, 30, "parado"), A(AlertKind.TaskDueSoon, 2, "em2"), A(AlertKind.TaskOverdue, 1, "atraso1"),
            A(AlertKind.TaskDueSoon, 0, "hoje"), A(AlertKind.TaskOverdue, 9, "atraso9")]);
        Assert.Equal(["atraso9", "atraso1", "hoje", "em2", "parado"], ordered.Select(a => a.TaskName));
    }
}
