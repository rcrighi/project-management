using Kronyx.Domain.Resources;
using Kronyx.Domain.Schedules;

namespace Kronyx.Domain.Calendars;

/// <summary>
/// Calendários de um projeto prontos para o agendamento. Sem recurso com calendário individual a tarefa usa o
/// calendário base padrão; com recursos que têm calendário individual vale o de cada um (semana útil e feriados do
/// base que ele segue, mais as ausências e feriados próprios) e a tarefa só avança nos dias em que todos trabalham.
/// </summary>
public sealed class ProjectCalendarSet : ICalendarResolver
{
    private readonly Dictionary<string, WorkingCalendar> _byResourceName = new(StringComparer.OrdinalIgnoreCase);

    public WorkingCalendar Default { get; }

    public ProjectCalendarSet(IReadOnlyList<ProjectCalendar> calendars, IReadOnlyList<CalendarEvent> events, IReadOnlyList<Resource> resources)
    {
        var bases = calendars.Where(c => c.Kind == CalendarKind.Base).ToList();
        var standard = bases.FirstOrDefault(c => c.IsDefault) ?? bases.FirstOrDefault();
        var eventsOf = events.ToLookup(e => e.CalendarId);
        Default = standard is null ? WorkingCalendar.Default : Build(standard, null);

        foreach (var calendar in calendars.Where(c => c.Kind == CalendarKind.Individual))
        {
            var resource = resources.FirstOrDefault(r => r.Id == calendar.ResourceId);
            if (resource is null) continue;
            var followed = bases.FirstOrDefault(b => b.Id == calendar.BaseCalendarId) ?? standard;
            _byResourceName[resource.Name] = followed is null ? Build(calendar, null) : Build(followed, calendar);
        }

        WorkingCalendar Build(ProjectCalendar baseCalendar, ProjectCalendar? own)
        {
            var blocked = eventsOf[baseCalendar.Id].Concat(own is null ? [] : eventsOf[own.Id]).Select(e => (e.Start, e.End));
            return WorkingCalendar.Of(baseCalendar.WorkDays, blocked);
        }
    }

    public WorkingCalendar For(string resourceNames)
    {
        if (_byResourceName.Count == 0 || string.IsNullOrWhiteSpace(resourceNames)) return Default;
        var found = resourceNames.Split([',', ';'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Select(n => _byResourceName.GetValueOrDefault(n)).OfType<WorkingCalendar>().Distinct().ToList();
        return found.Count == 0 ? Default : WorkingCalendar.All(found);
    }
}
