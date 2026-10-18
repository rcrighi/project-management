namespace Kronyx.Application.Calendars;

public interface ICalendarService
{
    /// <summary>Calendários do projeto (garante que exista ao menos o calendário base padrão).</summary>
    Task<IReadOnlyList<CalendarResponse>> ListAsync(Guid projectId, CancellationToken ct = default);
    Task<CalendarResponse> CreateBaseAsync(Guid projectId, CalendarRequest request, CancellationToken ct = default);
    Task<CalendarResponse> UpdateBaseAsync(Guid projectId, Guid id, CalendarRequest request, CancellationToken ct = default);
    Task DeleteAsync(Guid projectId, Guid id, CancellationToken ct = default);
    /// <summary>Cria (ou atualiza) o calendário individual da pessoa, definindo qual calendário base ele segue.</summary>
    Task<CalendarResponse> SetResourceCalendarAsync(Guid projectId, Guid resourceId, ResourceCalendarRequest request, CancellationToken ct = default);
    Task<CalendarResponse> AddEventAsync(Guid projectId, Guid calendarId, CalendarEventRequest request, CancellationToken ct = default);
    Task<CalendarResponse> UpdateEventAsync(Guid projectId, Guid calendarId, Guid eventId, CalendarEventRequest request, CancellationToken ct = default);
    Task<CalendarResponse> DeleteEventAsync(Guid projectId, Guid calendarId, Guid eventId, CancellationToken ct = default);
}
