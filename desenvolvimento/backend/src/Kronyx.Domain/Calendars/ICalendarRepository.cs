namespace Kronyx.Domain.Calendars;

public interface ICalendarRepository
{
    Task<IReadOnlyList<ProjectCalendar>> ListAsync(Guid projectId, CancellationToken ct = default);
    Task<ProjectCalendar?> GetByIdAsync(Guid projectId, Guid id, CancellationToken ct = default);
    Task<ProjectCalendar?> GetByResourceAsync(Guid projectId, Guid resourceId, CancellationToken ct = default);
    Task<bool> BaseNameExistsAsync(Guid projectId, string name, Guid? exceptId, CancellationToken ct = default);
    Task<int> CountFollowersAsync(Guid baseCalendarId, CancellationToken ct = default);
    /// <summary>Todos os feriados/ausências dos calendários do projeto.</summary>
    Task<IReadOnlyList<CalendarEvent>> ListEventsAsync(Guid projectId, CancellationToken ct = default);
    Task<CalendarEvent?> GetEventAsync(Guid calendarId, Guid eventId, CancellationToken ct = default);
    Task AddAsync(ProjectCalendar calendar, CancellationToken ct = default);
    Task AddEventAsync(CalendarEvent calendarEvent, CancellationToken ct = default);
    void Remove(ProjectCalendar calendar);
    void RemoveEvent(CalendarEvent calendarEvent);
    /// <summary>Remove as ausências/feriados do calendário (usado ao excluí-lo).</summary>
    Task RemoveEventsOfAsync(Guid calendarId, CancellationToken ct = default);
    Task SaveChangesAsync(CancellationToken ct = default);
}
