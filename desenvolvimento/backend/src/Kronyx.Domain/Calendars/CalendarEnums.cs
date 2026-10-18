namespace Kronyx.Domain.Calendars;

/// <summary>Base: define a semana útil e os feriados do projeto. Individual: pertence a uma pessoa e segue um calendário base.</summary>
public enum CalendarKind { Base, Individual }

public enum CalendarEventType { Holiday, Vacation, Leave, TimeOff, Other }
