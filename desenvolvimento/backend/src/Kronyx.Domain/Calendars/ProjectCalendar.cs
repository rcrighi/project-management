using Kronyx.Domain.Common;

namespace Kronyx.Domain.Calendars;

/// <summary>
/// Calendário de um projeto. O calendário base define a semana útil e os feriados; o calendário individual de uma
/// pessoa (recurso) segue um calendário base e acrescenta as ausências e feriados próprios dela.
/// </summary>
public class ProjectCalendar : Entity
{
    public const int MaxNameLength = 100;
    /// <summary>Segunda a sexta (bit n = <see cref="DayOfWeek"/> n; domingo = 0).</summary>
    public const int DefaultWorkDays = 0b0111110;

    public Guid ProjectId { get; private set; }
    public CalendarKind Kind { get; private set; }
    /// <summary>Nome do calendário base; vazio no individual (usa o nome da pessoa).</summary>
    public string Name { get; private set; } = string.Empty;
    /// <summary>Dias úteis da semana (somente no calendário base); o individual segue o do seu base.</summary>
    public int WorkDays { get; private set; } = DefaultWorkDays;
    /// <summary>Base seguido por padrão pelos calendários individuais (um por projeto).</summary>
    public bool IsDefault { get; private set; }
    public Guid? BaseCalendarId { get; private set; }
    public Guid? ResourceId { get; private set; }
    public DateTime CreatedAt { get; private set; } = DateTime.UtcNow;

    private ProjectCalendar() { }

    public static ProjectCalendar CreateBase(Guid projectId, string name, IEnumerable<int> workDays, bool isDefault)
    {
        var calendar = new ProjectCalendar { ProjectId = projectId, Kind = CalendarKind.Base, IsDefault = isDefault };
        calendar.Update(name, workDays);
        return calendar;
    }

    public static ProjectCalendar CreateIndividual(Guid projectId, Guid resourceId, Guid baseCalendarId)
        => new() { ProjectId = projectId, Kind = CalendarKind.Individual, ResourceId = resourceId, BaseCalendarId = baseCalendarId };

    public void Update(string name, IEnumerable<int> workDays)
    {
        if (Kind != CalendarKind.Base) throw new DomainException("Somente o calendário base tem nome e semana útil próprios.");
        var title = (name ?? string.Empty).Trim();
        if (title.Length == 0) throw new DomainException("O nome do calendário é obrigatório.");
        if (title.Length > MaxNameLength) throw new DomainException($"O nome deve ter no máximo {MaxNameLength} caracteres.");
        var days = workDays.Distinct().ToList();
        if (days.Any(d => d is < 0 or > 6)) throw new DomainException("Dia da semana inválido.");
        if (days.Count == 0) throw new DomainException("Selecione ao menos um dia útil na semana.");
        Name = title;
        WorkDays = days.Aggregate(0, (mask, d) => mask | (1 << d));
    }

    public IReadOnlyList<int> WorkDayList => Enumerable.Range(0, 7).Where(d => (WorkDays & (1 << d)) != 0).ToList();

    public void SetDefault(bool value) => IsDefault = value;

    public void Follow(Guid baseCalendarId)
    {
        if (Kind != CalendarKind.Individual) throw new DomainException("Somente o calendário individual segue um calendário base.");
        BaseCalendarId = baseCalendarId;
    }
}
