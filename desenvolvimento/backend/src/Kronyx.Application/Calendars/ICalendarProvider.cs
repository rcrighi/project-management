using Kronyx.Domain.Calendars;
using Kronyx.Domain.Resources;
using Kronyx.Domain.Schedules;

namespace Kronyx.Application.Calendars;

/// <summary>Carrega os calendários do projeto (base padrão e individuais dos recursos) para o agendamento do cronograma.</summary>
public interface ICalendarProvider
{
    Task<ICalendarResolver> GetAsync(Guid projectId, CancellationToken ct = default);
}

public class CalendarProvider(ICalendarRepository calendars, IResourceRepository resources) : ICalendarProvider
{
    public async Task<ICalendarResolver> GetAsync(Guid projectId, CancellationToken ct = default)
    {
        var all = await calendars.ListAsync(projectId, ct);
        if (all.Count == 0) return DefaultCalendarResolver.Instance; // projeto sem calendários: segunda a sexta
        return new ProjectCalendarSet(all, await calendars.ListEventsAsync(projectId, ct), await resources.ListAsync(projectId, ct));
    }
}
