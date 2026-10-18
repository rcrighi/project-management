using Kronyx.Domain.Alerts;
using Kronyx.Domain.Audit;
using Kronyx.Domain.Projects;
using Kronyx.Domain.Schedules;

namespace Kronyx.Tests.Domain;

public class TaskTrackingRulesTests
{
    // 2026-10-21 é uma quarta-feira.
    private static readonly DateOnly Today = new(2026, 10, 21);
    private static DateOnly D(int day) => new(2026, 10, day);

    private static Project NewProject(ProjectStatus status = ProjectStatus.InProgress) => Project.Create("Portal", ProjectType.Web, "1.0", status, null);

    private static IReadOnlyList<ScheduleTask> Tasks(params (string Name, DateOnly Start, int Percent)[] items)
    {
        var s = new Schedule(Guid.NewGuid(), []);
        foreach (var (name, start, percent) in items)
        {
            var t = s.AddTask(s.Tasks.LastOrDefault()?.Id, name, 3, start);
            s.UpdateTask(t.Id, new TaskEdit(name, 3, start, percent, null, null, []));
        }
        return s.Tasks;
    }

    private static TaskTrackingHistory History(IReadOnlyList<ScheduleTask> tasks, params (int Index, DateOnly Last)[] updates)
        => new(updates.ToDictionary(u => tasks[u.Index].Id, u => u.Last), new Dictionary<Guid, DateOnly>());

    private static List<DeadlineAlert> Run(IReadOnlyList<ScheduleTask> tasks, TaskTrackingHistory history, int days = 1, Project? project = null)
        => TaskTrackingRules.ForTasks(project ?? NewProject(), tasks, history, Today, days).ToList();

    // ---------- dias úteis ----------

    [Fact]
    public void WorkdaysBetween_CountsOnlyBusinessDays_AfterTheStartAndUpToToday()
    {
        Assert.Equal(1, TaskTrackingRules.WorkdaysBetween(D(20), D(21)));   // ter → qua
        Assert.Equal(0, TaskTrackingRules.WorkdaysBetween(D(21), D(21)));   // mesmo dia
        Assert.Equal(0, TaskTrackingRules.WorkdaysBetween(D(22), D(21)));   // futuro
        Assert.Equal(1, TaskTrackingRules.WorkdaysBetween(D(23), D(26)));   // sex → seg (fim de semana não conta)
        Assert.Equal(0, TaskTrackingRules.WorkdaysBetween(D(23), D(25)));   // sex → dom
        Assert.Equal(5, TaskTrackingRules.WorkdaysBetween(D(14), D(21)));
    }

    // ---------- o que conta como atualização ----------

    [Theory]
    [InlineData(AuditAction.StatusChanged, "[]", true)]
    [InlineData(AuditAction.CommentAdded, "[]", true)]
    [InlineData(AuditAction.CommentEdited, "[]", true)]
    [InlineData(AuditAction.ImpactAdded, "[]", true)]
    [InlineData(AuditAction.ImpactEdited, "[]", true)]
    [InlineData(AuditAction.ImpactResolved, "[]", true)]
    [InlineData(AuditAction.ImpactReopened, "[]", true)]
    [InlineData(AuditAction.Updated, """[{"field":"percentComplete","from":"0","to":"20"}]""", true)]
    [InlineData(AuditAction.Updated, """[{"field":"notes","from":"","to":"aguardando o cliente"}]""", true)]
    [InlineData(AuditAction.Updated, """[{"field":"status","from":"New","to":"Active"}]""", true)]
    [InlineData(AuditAction.Updated, """[{"field":"name","from":"A","to":"B"},{"field":"durationDays","from":"3","to":"5"},{"field":"start","from":"a","to":"b"}]""", false)]
    [InlineData(AuditAction.Updated, """[{"field":"resourceNames","from":"","to":"Ana"}]""", false)]
    [InlineData(AuditAction.Created, "[]", false)]
    [InlineData(AuditAction.Recalculated, """[{"field":"percentComplete","from":"0","to":"20"}]""", false)]
    [InlineData(AuditAction.Moved, "[]", false)]
    [InlineData(AuditAction.CommentRemoved, "[]", false)]
    [InlineData(AuditAction.ImpactRemoved, "[]", false)]
    [InlineData(AuditAction.Updated, "isto não é json", false)]
    public void CountsAsUpdate(AuditAction action, string changes, bool expected) => Assert.Equal(expected, TaskTrackingRules.CountsAsUpdate(action, changes));

    // ---------- a regra do exemplo: previsto para ontem, hoje precisa de atualização ----------

    [Fact]
    public void TaskDueToStartYesterday_WithoutAnyUpdate_IsFlagged_WithTheIdleWorkdays()
    {
        var tasks = Tasks(("Integrar gateway", D(20), 0));
        var a = Assert.Single(Run(tasks, TaskTrackingHistory.Empty));
        Assert.Equal((AlertKind.TaskNoUpdate, "Integrar gateway", 1), (a.Kind, a.TaskName, a.Days));
        Assert.Equal(tasks[0].Id, a.TaskId);
        Assert.Equal(tasks[0].Finish, a.Finish);
    }

    [Fact]
    public void TaskStartingToday_NeedsNoUpdateYet()
        => Assert.Empty(Run(Tasks(("Começa hoje", D(21), 0)), TaskTrackingHistory.Empty));

    [Fact]
    public void TaskStartingInTheFuture_IsNotTracked()
        => Assert.Empty(Run(Tasks(("Futura", D(23), 0)), TaskTrackingHistory.Empty, days: 1));

    [Fact]
    public void AnUpdateToday_ClearsTheAlert_AnUpdateYesterdayDoesNotWithOneDayLimit()
    {
        var tasks = Tasks(("A", D(14), 30));
        Assert.Empty(Run(tasks, History(tasks, (0, Today))));
        var a = Assert.Single(Run(tasks, History(tasks, (0, D(20)))));
        Assert.Equal(1, a.Days);
    }

    [Fact]
    public void LongerLimit_GivesMoreRoom()
    {
        var tasks = Tasks(("A", D(14), 30));
        var history = History(tasks, (0, D(19))); // atualizada segunda: 2 dias úteis sem atualização na quarta
        Assert.Equal(2, Assert.Single(Run(tasks, history, days: 2)).Days);
        Assert.Empty(Run(tasks, history, days: 3));
    }

    [Fact]
    public void WeekendsDoNotCount()
    {
        var tasks = Tasks(("Sexta", D(23), 0));
        Assert.Empty(TaskTrackingRules.ForTasks(NewProject(), tasks, TaskTrackingHistory.Empty, D(25), 1));   // domingo
        var monday = Assert.Single(TaskTrackingRules.ForTasks(NewProject(), tasks, TaskTrackingHistory.Empty, D(26), 1)); // segunda: 1 dia útil
        Assert.Equal(1, monday.Days);
    }

    [Fact]
    public void TaskCreatedLate_CountsFromItsCreation_NotFromThePastStart()
    {
        var tasks = Tasks(("Cadastrada hoje com início passado", D(1), 0));
        var created = new TaskTrackingHistory(new Dictionary<Guid, DateOnly>(), new Dictionary<Guid, DateOnly> { [tasks[0].Id] = Today });
        Assert.Empty(Run(tasks, created));
        Assert.Single(Run(tasks, TaskTrackingHistory.Empty)); // sem registro de criação, vale o início previsto
    }

    // ---------- quem fica de fora ----------

    [Fact]
    public void CompletedTasks_Phases_AndProjectsNotMonitored_AreIgnored()
    {
        var s = new Schedule(Guid.NewGuid(), []);
        var phase = s.AddTask(null, "Fase", 0, D(14));
        var leaf = s.AddTask(phase.Id, "Dentro da fase", 3, D(14));
        s.Indent(leaf.Id);
        var done = s.AddTask(leaf.Id, "Concluída", 3, D(14));
        s.UpdateTask(done.Id, new TaskEdit("Concluída", 3, D(14), 100, null, null, []));
        s.UpdateTask(leaf.Id, new TaskEdit("Dentro da fase", 3, D(14), 10, null, null, []));

        var flagged = Run(s.Tasks, TaskTrackingHistory.Empty).Select(a => a.TaskName).ToList();
        Assert.Equal(["Dentro da fase"], flagged);                                  // fase e concluída ficam de fora
        Assert.Empty(Run(s.Tasks, TaskTrackingHistory.Empty, project: NewProject(ProjectStatus.OnHold)));
        Assert.Empty(Run(s.Tasks, TaskTrackingHistory.Empty, project: NewProject(ProjectStatus.Completed)));
    }

    [Fact]
    public void Pending_ListsTheTasksThatNeedFollowUp_WithTheirRowNumber()
    {
        var tasks = Tasks(("A", D(14), 0), ("B", D(23), 0), ("C", D(14), 50));
        Assert.Equal([(1, "A"), (3, "C")], TaskTrackingRules.Pending(tasks, TaskTrackingHistory.Empty, Today).Select(p => (p.Row, p.Task.Name)));
    }
}
