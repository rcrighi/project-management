using Kronyx.Domain.Common;
using Kronyx.Domain.Schedules;

namespace Kronyx.Tests.Domain;

public class ScheduleTests
{
    // 2026-10-19 é uma segunda-feira.
    private static readonly DateOnly Mon = new(2026, 10, 19);
    private static DateOnly D(int day) => new(2026, 10, day);

    private static Schedule NewSchedule() => new(Guid.NewGuid(), []);

    private static TaskEdit Edit(string name, int dur, DateOnly start, params TaskDependency[] preds)
        => new(name, dur, start, 0, null, null, preds);

    private static ScheduleTask Add(Schedule s, string name, int dur, Guid? after = null, DateOnly? start = null)
    {
        var t = s.AddTask(after ?? s.Tasks.LastOrDefault()?.Id, name, dur, start ?? Mon);
        s.UpdateTask(t.Id, Edit(name, dur, start ?? Mon));
        return t;
    }

    [Fact]
    public void WorkCalendar_SkipsWeekends()
    {
        Assert.Equal(D(26), WorkCalendar.Next(D(24)));       // sábado -> segunda
        Assert.Equal(D(23), WorkCalendar.Previous(D(25)));   // domingo -> sexta
        Assert.Equal(D(23), WorkCalendar.AddWorkdays(D(19), 4));
        Assert.Equal(D(26), WorkCalendar.AddWorkdays(D(19), 5));
        Assert.Equal(D(19), WorkCalendar.AddWorkdays(D(26), -5));
        Assert.Equal(5, WorkCalendar.CountWorkdays(D(19), D(25)));
    }

    [Fact]
    public void Leaf_FinishUsesWorkingDays_AndWeekendStartMovesToMonday()
    {
        var s = NewSchedule();
        var a = Add(s, "A", 5, start: D(17)); // sábado

        Assert.Equal(D(19), a.Start);
        Assert.Equal(D(23), a.Finish);
    }

    [Fact]
    public void Milestone_HasZeroDurationAndSameDay()
    {
        var s = NewSchedule();
        var m = Add(s, "Marco", 0);

        Assert.Equal(m.Start, m.Finish);
    }

    [Fact]
    public void FinishToStart_StartsNextWorkday_WithLag()
    {
        var s = NewSchedule();
        var a = Add(s, "A", 5);
        var b = Add(s, "B", 2);
        s.UpdateTask(b.Id, Edit("B", 2, Mon, new TaskDependency(a.Id, DependencyType.FS, 0)));
        Assert.Equal(D(26), b.Start);
        Assert.Equal(D(27), b.Finish);

        s.UpdateTask(b.Id, Edit("B", 2, Mon, new TaskDependency(a.Id, DependencyType.FS, 2)));
        Assert.Equal(D(28), b.Start);

        s.UpdateTask(b.Id, Edit("B", 2, Mon, new TaskDependency(a.Id, DependencyType.FS, -1)));
        Assert.Equal(D(23), b.Start); // antecipação de 1 dia
    }

    [Fact]
    public void StartToStart_FinishToFinish_StartToFinish()
    {
        var s = NewSchedule();
        var a = Add(s, "A", 5);
        var b = Add(s, "B", 3);

        s.UpdateTask(b.Id, Edit("B", 3, Mon, new TaskDependency(a.Id, DependencyType.SS, 1)));
        Assert.Equal(D(20), b.Start);

        s.UpdateTask(b.Id, Edit("B", 3, Mon, new TaskDependency(a.Id, DependencyType.FF, 0)));
        Assert.Equal(D(23), b.Finish);
        Assert.Equal(D(21), b.Start);

        s.UpdateTask(b.Id, Edit("B", 3, Mon, new TaskDependency(a.Id, DependencyType.SF, 3)));
        Assert.Equal(D(22), b.Finish);
    }

    [Fact]
    public void PlannedStart_ActsAsNoEarlierThan_AndChangesPropagate()
    {
        var s = NewSchedule();
        var a = Add(s, "A", 2);
        var b = Add(s, "B", 2);
        s.UpdateTask(b.Id, Edit("B", 2, D(19), new TaskDependency(a.Id, DependencyType.FS, 0)));
        Assert.Equal(D(21), b.Start);

        s.UpdateTask(a.Id, Edit("A", 4, Mon));          // A termina quinta -> B começa sexta
        Assert.Equal(D(23), b.Start);

        s.UpdateTask(b.Id, Edit("B", 2, D(28), new TaskDependency(a.Id, DependencyType.FS, 0)));
        Assert.Equal(D(28), b.Start);                   // início desejado vence a predecessora
    }

    [Fact]
    public void Indent_CreatesSummary_RolledUpFromChildren()
    {
        var s = NewSchedule();
        var summary = Add(s, "Fase 1", 1);
        var a = Add(s, "A", 3);
        var b = Add(s, "B", 2, start: D(21));
        s.UpdateTask(a.Id, new TaskEdit("A", 3, Mon, 100, null, null, []));
        s.Indent(a.Id);
        s.Indent(b.Id);

        Assert.True(s.IsSummary(summary));
        Assert.Equal(Mon, summary.Start);
        Assert.Equal(D(22), summary.Finish);
        Assert.Equal(4, summary.DurationDays);
        Assert.Equal(60, summary.PercentComplete); // (3*100 + 2*0)/5
    }

    [Fact]
    public void Summary_IgnoresDateEdits_ButAcceptsName()
    {
        var s = NewSchedule();
        var summary = Add(s, "Fase", 1);
        var child = Add(s, "Filho", 2);
        s.Indent(child.Id);

        s.UpdateTask(summary.Id, Edit("Fase renomeada", 99, D(30)));

        Assert.Equal("Fase renomeada", summary.Name);
        Assert.Equal(Mon, summary.Start);
        Assert.Equal(2, summary.DurationDays);
    }

    [Fact]
    public void Indent_Rules()
    {
        var s = NewSchedule();
        var a = Add(s, "A", 1);
        var b = Add(s, "B", 1);

        Assert.Throws<DomainException>(() => s.Indent(a.Id));   // primeira tarefa
        s.Indent(b.Id);
        Assert.Equal(1, b.Level);
        Assert.Throws<DomainException>(() => s.Indent(b.Id));   // já é filha direta de A
        s.Outdent(b.Id);
        Assert.Equal(0, b.Level);
        Assert.Throws<DomainException>(() => s.Outdent(b.Id));
    }

    [Fact]
    public void Indent_MovesWholeBlock()
    {
        var s = NewSchedule();
        var a = Add(s, "A", 1);
        var b = Add(s, "B", 1);
        var c = Add(s, "C", 1);
        s.Indent(c.Id);               // C filha de B
        s.Indent(b.Id);               // B (com C) filha de A

        Assert.Equal([0, 1, 2], s.Tasks.Select(t => t.Level));
        Assert.True(s.IsSummary(a));
    }

    [Fact]
    public void Remove_DeletesSubtree_AndCleansDependencies()
    {
        var s = NewSchedule();
        var summary = Add(s, "Fase", 1);
        var child = Add(s, "Filho", 2);
        var other = Add(s, "Outra", 1);
        s.Indent(child.Id);
        s.UpdateTask(other.Id, Edit("Outra", 1, Mon, new TaskDependency(child.Id, DependencyType.FS, 0)));

        s.RemoveTask(summary.Id);

        Assert.Equal([other.Id], s.Tasks.Select(t => t.Id));
        Assert.Empty(other.Dependencies);
        Assert.Equal(2, s.Removed.Count);
    }

    [Fact]
    public void Move_SwapsSiblingBlocks()
    {
        var s = NewSchedule();
        var a = Add(s, "A", 1);
        var a1 = Add(s, "A1", 1);
        var b = Add(s, "B", 1);
        s.Indent(a1.Id);

        s.Move(b.Id, MoveDirection.Up);
        Assert.Equal(["B", "A", "A1"], s.Tasks.Select(t => t.Name));
        s.Move(b.Id, MoveDirection.Down);
        Assert.Equal(["A", "A1", "B"], s.Tasks.Select(t => t.Name));

        Assert.Throws<DomainException>(() => s.Move(a.Id, MoveDirection.Up));
        Assert.Throws<DomainException>(() => s.Move(b.Id, MoveDirection.Down));
        Assert.Throws<DomainException>(() => s.Move(a1.Id, MoveDirection.Up));
    }

    [Fact]
    public void Dependencies_AreValidated()
    {
        var s = NewSchedule();
        var a = Add(s, "A", 1);
        var b = Add(s, "B", 1);

        Assert.Throws<DomainException>(() => s.UpdateTask(a.Id, Edit("A", 1, Mon, new TaskDependency(a.Id, DependencyType.FS, 0))));
        Assert.Throws<DomainException>(() => s.UpdateTask(a.Id, Edit("A", 1, Mon, new TaskDependency(Guid.NewGuid(), DependencyType.FS, 0))));
        Assert.Throws<DomainException>(() => s.UpdateTask(b.Id, Edit("B", 1, Mon, new TaskDependency(a.Id, DependencyType.FS, 0), new TaskDependency(a.Id, DependencyType.SS, 0))));
        Assert.Throws<DomainException>(() => s.UpdateTask(b.Id, Edit("B", 1, Mon, new TaskDependency(a.Id, DependencyType.FS, 999))));
    }

    [Fact]
    public void CircularDependency_IsDetected()
    {
        var s = NewSchedule();
        var a = Add(s, "A", 2);
        var b = Add(s, "B", 2);
        s.UpdateTask(b.Id, Edit("B", 2, Mon, new TaskDependency(a.Id, DependencyType.FS, 0)));

        var ex = Assert.Throws<DomainException>(() => s.UpdateTask(a.Id, Edit("A", 2, Mon, new TaskDependency(b.Id, DependencyType.FS, 0))));
        Assert.Contains("circular", ex.Message);
    }

    [Theory]
    [InlineData("", 1, 0)]
    [InlineData("A", -1, 0)]
    [InlineData("A", 1, 101)]
    [InlineData("A", 99999, 0)]
    public void Edit_RejectsInvalidValues(string name, int dur, int pct)
    {
        var s = NewSchedule();
        var a = Add(s, "A", 1);
        Assert.Throws<DomainException>(() => s.UpdateTask(a.Id, new TaskEdit(name, dur, Mon, pct, null, null, [])));
    }

    [Fact]
    public void SuccessorOfSummary_WaitsForAllChildren()
    {
        var s = NewSchedule();
        var phase = Add(s, "Fase", 1);
        var c1 = Add(s, "C1", 2);
        var c2 = Add(s, "C2", 3);
        var after = Add(s, "Depois", 1);
        s.Indent(c1.Id);
        s.Indent(c2.Id);
        s.UpdateTask(after.Id, Edit("Depois", 1, Mon, new TaskDependency(phase.Id, DependencyType.FS, 0)));

        Assert.Equal(D(21), phase.Finish);
        Assert.Equal(D(22), after.Start);
    }

    [Fact]
    public void Status_ClosedSetsHundredPercent_AndLeavingClosedLowersIt()
    {
        var s = NewSchedule();
        var a = Add(s, "A", 3);

        s.SetStatus(a.Id, BoardStatus.Active);
        Assert.Equal(BoardStatus.Active, a.Status);
        Assert.Equal(0, a.PercentComplete);

        s.SetStatus(a.Id, BoardStatus.Closed);
        Assert.Equal(100, a.PercentComplete);

        s.SetStatus(a.Id, BoardStatus.Active);
        Assert.Equal(50, a.PercentComplete);
        s.SetStatus(a.Id, BoardStatus.Closed);
        s.SetStatus(a.Id, BoardStatus.Resolved);
        Assert.Equal(90, a.PercentComplete);
        s.SetStatus(a.Id, BoardStatus.New);
        Assert.Equal(0, a.PercentComplete);

        s.SetStatus(a.Id, BoardStatus.Resolved);   // vindo de New: sobe para pelo menos 90%
        Assert.Equal(90, a.PercentComplete);
    }

    [Fact]
    public void Status_FollowsPercentEditedInTheSchedule()
    {
        var s = NewSchedule();
        var a = Add(s, "A", 3);

        s.UpdateTask(a.Id, new TaskEdit("A", 3, Mon, 40, null, null, []));
        Assert.Equal(BoardStatus.Active, a.Status);

        s.UpdateTask(a.Id, new TaskEdit("A", 3, Mon, 100, null, null, []));
        Assert.Equal(BoardStatus.Closed, a.Status);

        s.UpdateTask(a.Id, new TaskEdit("A", 3, Mon, 0, null, null, []));
        Assert.Equal(BoardStatus.New, a.Status);
    }

    [Fact]
    public void Status_IsKeptWhenPercentDoesNotChange()
    {
        var s = NewSchedule();
        var a = Add(s, "A", 3);
        s.SetStatus(a.Id, BoardStatus.Closed);
        s.SetStatus(a.Id, BoardStatus.Resolved);

        s.UpdateTask(a.Id, new TaskEdit("Renomeada", 3, Mon, 90, null, null, []));

        Assert.Equal(BoardStatus.Resolved, a.Status);
    }

    [Fact]
    public void Status_SummaryCannotHaveStatus_AndParentPercentFollowsChildren()
    {
        var s = NewSchedule();
        var phase = Add(s, "Fase", 1);
        var c1 = Add(s, "C1", 2);
        var c2 = Add(s, "C2", 2);
        s.Indent(c1.Id);
        s.Indent(c2.Id);

        Assert.Throws<DomainException>(() => s.SetStatus(phase.Id, BoardStatus.Active));
        s.SetStatus(c1.Id, BoardStatus.Closed);
        Assert.Equal(50, phase.PercentComplete);
    }
    [Fact]
    public void CriticalPath_Chain_IsCritical_AndIndependentTaskHasSlack()
    {
        var s = NewSchedule();
        var a = Add(s, "A", 5);
        var b = Add(s, "B", 2);
        var c = Add(s, "C", 1);
        s.UpdateTask(b.Id, Edit("B", 2, Mon, new TaskDependency(a.Id, DependencyType.FS, 0)));

        var cp = s.CriticalPath();
        Assert.True(cp[a.Id].IsCritical);
        Assert.True(cp[b.Id].IsCritical);
        Assert.False(cp[c.Id].IsCritical);
        Assert.Equal(6, cp[c.Id].SlackDays); // C pode andar de 19/10 até 27/10 (término do projeto)
    }

    [Fact]
    public void CriticalPath_ShorterParallelBranch_HasSlackEqualToTheDifference()
    {
        var s = NewSchedule();
        var a = Add(s, "A", 5);
        var b = Add(s, "B", 2);
        var c = Add(s, "C", 2);
        s.UpdateTask(c.Id, Edit("C", 2, Mon, new TaskDependency(a.Id, DependencyType.FS, 0), new TaskDependency(b.Id, DependencyType.FS, 0)));

        var cp = s.CriticalPath();
        Assert.True(cp[a.Id].IsCritical);
        Assert.True(cp[c.Id].IsCritical);
        Assert.Equal(3, cp[b.Id].SlackDays);
        Assert.False(cp[b.Id].IsCritical);
    }

    [Fact]
    public void CriticalPath_StartToStartLink_LeavesSuccessorWithSlack()
    {
        var s = NewSchedule();
        var a = Add(s, "A", 5);
        var b = Add(s, "B", 3);
        s.UpdateTask(b.Id, Edit("B", 3, Mon, new TaskDependency(a.Id, DependencyType.SS, 1)));

        var cp = s.CriticalPath();
        Assert.True(cp[a.Id].IsCritical);
        Assert.Equal(1, cp[b.Id].SlackDays);
    }

    [Fact]
    public void CriticalPath_Summary_IsCriticalWhenAnyChildIs()
    {
        var s = NewSchedule();
        var phase = Add(s, "Fase", 1);
        var c1 = Add(s, "C1", 5);
        var c2 = Add(s, "C2", 1);
        s.Indent(c1.Id);
        s.Indent(c2.Id);

        var cp = s.CriticalPath();
        Assert.True(cp[phase.Id].IsCritical);
        Assert.True(cp[c1.Id].IsCritical);
        Assert.False(cp[c2.Id].IsCritical);
    }

    [Fact]
    public void Baseline_FreezesDates_UntilReplacedOrCleared()
    {
        var s = NewSchedule();
        var a = Add(s, "A", 5);
        var b = Add(s, "B", 2);
        s.UpdateTask(b.Id, Edit("B", 2, Mon, new TaskDependency(a.Id, DependencyType.FS, 0)));
        Assert.False(s.HasBaseline);

        s.SaveBaseline();
        Assert.True(s.HasBaseline);
        Assert.Equal(D(27), b.BaselineFinish);

        s.UpdateTask(a.Id, Edit("A", 10, Mon)); // o atraso empurra B
        Assert.Equal(D(27), b.BaselineFinish);
        Assert.True(b.Finish > b.BaselineFinish);

        s.SaveBaseline();
        Assert.Equal(b.Finish, b.BaselineFinish);

        s.ClearBaseline();
        Assert.False(s.HasBaseline);
        Assert.Null(a.BaselineStart);
    }

    [Fact]
    public void Baseline_RequiresTasks() => Assert.Throws<DomainException>(() => NewSchedule().SaveBaseline());
}
