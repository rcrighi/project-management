using Kronyx.Domain.Calendars;

namespace Kronyx.Application.Calendars;

/// <summary>Calendário base: nome, dias úteis da semana (0 = domingo ... 6 = sábado) e se é o padrão do projeto.</summary>
public record CalendarRequest(string Name, IReadOnlyList<int> WorkDays, bool IsDefault);

/// <summary>Calendário individual de uma pessoa: o calendário base que ela segue (vazio = o padrão do projeto).</summary>
public record ResourceCalendarRequest(Guid? BaseCalendarId);

public record CalendarEventRequest(CalendarEventType Type, string Title, DateOnly Start, DateOnly End);

public record CalendarEventResponse(Guid Id, CalendarEventType Type, string Title, DateOnly Start, DateOnly End)
{
    public static CalendarEventResponse From(CalendarEvent e) => new(e.Id, e.Type, e.Title, e.Start, e.End);
}

/// <summary>Calendário com seus feriados/ausências. No individual, <c>Name</c> é o nome da pessoa e a semana útil vem do base.</summary>
public record CalendarResponse(
    Guid Id, string Name, CalendarKind Kind, IReadOnlyList<int> WorkDays, bool IsDefault,
    Guid? BaseCalendarId, Guid? ResourceId, int Followers, IReadOnlyList<CalendarEventResponse> Events);
