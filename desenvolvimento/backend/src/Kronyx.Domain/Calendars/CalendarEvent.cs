using Kronyx.Domain.Common;

namespace Kronyx.Domain.Calendars;

/// <summary>Feriado ou ausência (férias, licença, folga...) de um calendário, em um dia ou período.</summary>
public class CalendarEvent : Entity
{
    public const int MaxTitleLength = 100;
    public const int MaxSpanDays = 366;

    public Guid CalendarId { get; private set; }
    public CalendarEventType Type { get; private set; }
    public string Title { get; private set; } = string.Empty;
    public DateOnly Start { get; private set; }
    public DateOnly End { get; private set; }

    private CalendarEvent() { }

    public static CalendarEvent Create(Guid calendarId, CalendarEventType type, string title, DateOnly start, DateOnly end)
    {
        var ev = new CalendarEvent { CalendarId = calendarId };
        ev.Update(type, title, start, end);
        return ev;
    }

    public void Update(CalendarEventType type, string title, DateOnly start, DateOnly end)
    {
        var text = (title ?? string.Empty).Trim();
        if (text.Length == 0) throw new DomainException("O título é obrigatório.");
        if (text.Length > MaxTitleLength) throw new DomainException($"O título deve ter no máximo {MaxTitleLength} caracteres.");
        if (!Enum.IsDefined(type)) throw new DomainException("Tipo inválido.");
        if (end < start) throw new DomainException("A data final não pode ser anterior à inicial.");
        if (end.DayNumber - start.DayNumber >= MaxSpanDays) throw new DomainException($"O período deve ter no máximo {MaxSpanDays} dias.");
        Type = type;
        Title = text;
        Start = start;
        End = end;
    }
}
