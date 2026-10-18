using Kronyx.Domain.Calendars;
using Kronyx.Domain.Resources;
using Kronyx.Domain.Schedules;

namespace Kronyx.Tests.Domain;

public class ScheduleCalendarsTests
{
    // 2026-10-19 é uma segunda-feira.
    private static readonly DateOnly Mon = new(2026, 10, 19);
    private static DateOnly D(int day) => new(2026, 10, day);
    private static readonly Guid Project = Guid.NewGuid();

    private static (ProjectCalendarSet Set, ProjectCalendar Base) Set(IEnumerable<int>? week = null, params (string Name, Action<Guid, List<CalendarEvent>>? Setup)[] people)
    {
        var baseCal = ProjectCalendar.CreateBase(Project, "Padrão", week ?? [1, 2, 3, 4, 5], true);
        var calendars = new List<ProjectCalendar> { baseCal };
        var events = new List<CalendarEvent>();
        var resources = new List<Resource>();
        foreach (var (name, setup) in people)
        {
            var r = Resource.Create(Project, name, null, 0);
            var c = ProjectCalendar.CreateIndividual(Project, r.Id, baseCal.Id);
            resources.Add(r);
            calendars.Add(c);
            setup?.Invoke(c.Id, events);
        }
        return (new ProjectCalendarSet(calendars, events, resources), baseCal);
    }

    private static Schedule Build(ICalendarResolver cal, int dur, string resources)
    {
        var s = new Schedule(Project, [], cal);
        var t = s.AddTask(null, "T", dur, Mon);
        s.UpdateTask(t.Id, new TaskEdit("T", dur, Mon, 0, resources, null, []));
        return s;
    }

    [Fact]
    public void WorkingCalendar_HonorsWeekAndBlockedRanges()
    {
        var cal = WorkingCalendar.Of(0b1111110, [(D(21), D(22))]); // seg–sáb, 21 e 22 bloqueados
        Assert.False(cal.IsWorkday(D(25)));          // domingo
        Assert.True(cal.IsWorkday(D(24)));           // sábado trabalhado
        Assert.Equal(D(23), cal.Next(D(21)));        // pula 21 e 22
        Assert.Equal(D(20), cal.Previous(D(22)));
        Assert.Equal(D(27), cal.AddWorkdays(D(23), 3)); // 24 (sáb), 26, 27
        Assert.Equal(4, cal.CountWorkdays(D(19), D(24)));  // 19, 20, 23, 24
    }

    [Fact]
    public void WorkingCalendar_WithoutCommonDays_Throws()
    {
        var seg = WorkingCalendar.Of(1 << 1, []);
        var ter = WorkingCalendar.Of(1 << 2, []);
        Assert.Throws<Kronyx.Domain.Common.DomainException>(() => WorkingCalendar.All([seg, ter]).Next(Mon));
    }

    [Fact]
    public void BaseCalendar_HolidayAndWorkweekMoveTheTasks()
    {
        var (set, baseCal) = Set();
        Assert.Equal(D(23), Build(set, 5, "").Tasks[0].Finish); // sem feriado: seg–sex

        var withHoliday = new ProjectCalendarSet([baseCal], [CalendarEvent.Create(baseCal.Id, CalendarEventType.Holiday, "Feriado", D(21), D(21))], []);
        Assert.Equal(D(26), Build(withHoliday, 5, "").Tasks[0].Finish); // quarta feriado: termina na segunda

        var saturdays = new ProjectCalendarSet([ProjectCalendar.CreateBase(Project, "Seg–sáb", [1, 2, 3, 4, 5, 6], true)], [], []);
        Assert.Equal(D(24), Build(saturdays, 5, "").Tasks[0].Finish.AddDays(1)); // 5 dias úteis = 19..23 (sábado só entra a partir do 6º)
        Assert.Equal(D(24), Build(saturdays, 6, "").Tasks[0].Finish);
    }

    [Fact]
    public void IndividualCalendar_AbsenceShiftsOnlyTheirTasks()
    {
        var (set, _) = Set(null, ("Ana", (id, ev) => ev.Add(CalendarEvent.Create(id, CalendarEventType.Vacation, "Férias", D(20), D(22)))), ("Bia", null));
        var ana = Build(set, 3, "Ana").Tasks[0];
        Assert.Equal(Mon, ana.Start);
        Assert.Equal(D(26), ana.Finish); // 19, 23, 26 (20–22 de férias)
        Assert.Equal(D(21), Build(set, 3, "Bia").Tasks[0].Finish);   // Bia não tem ausência
        Assert.Equal(D(21), Build(set, 3, "Ninguém").Tasks[0].Finish); // nome sem calendário usa o padrão
    }

    [Fact]
    public void Task_WithSeveralResources_NeedsEveryoneAvailable()
    {
        var (set, _) = Set(null,
            ("Ana", (id, ev) => ev.Add(CalendarEvent.Create(id, CalendarEventType.Vacation, "Férias", D(20), D(20)))),
            ("Bia", (id, ev) => ev.Add(CalendarEvent.Create(id, CalendarEventType.Leave, "Atestado", D(21), D(21)))));
        Assert.Equal(D(23), Build(set, 3, "Ana, Bia").Tasks[0].Finish); // 19, 22, 23 (20 e 21 alguém ausente)
    }

    [Fact]
    public void IndividualCalendar_FollowsTheChosenBaseWeek()
    {
        var work6 = ProjectCalendar.CreateBase(Project, "Seg–sáb", [1, 2, 3, 4, 5, 6], false);
        var std = ProjectCalendar.CreateBase(Project, "Padrão", [1, 2, 3, 4, 5], true);
        var r = Resource.Create(Project, "Caio", null, 0);
        var mine = ProjectCalendar.CreateIndividual(Project, r.Id, work6.Id);
        var set = new ProjectCalendarSet([std, work6, mine], [], [r]);
        Assert.Equal(D(24), Build(set, 6, "Caio").Tasks[0].Finish); // trabalha no sábado
        Assert.Equal(D(26), Build(set, 6, "").Tasks[0].Finish);     // sem recurso: padrão seg–sex
    }

    [Fact]
    public void CriticalPath_StillWorksWithCustomCalendars()
    {
        var (set, _) = Set(null, ("Ana", (id, ev) => ev.Add(CalendarEvent.Create(id, CalendarEventType.Vacation, "Férias", D(20), D(22)))));
        var s = new Schedule(Project, [], set);
        var a = s.AddTask(null, "A", 3, Mon);
        s.UpdateTask(a.Id, new TaskEdit("A", 3, Mon, 0, "Ana", null, []));
        var b = s.AddTask(a.Id, "B", 2, Mon);
        s.UpdateTask(b.Id, new TaskEdit("B", 2, Mon, 0, null, null, [new TaskDependency(a.Id, DependencyType.FS, 0)]));
        var slack = s.CriticalPath();
        Assert.True(slack[a.Id].IsCritical);
        Assert.True(slack[b.Id].IsCritical);
    }
}
