using Kronyx.Domain.Common;

namespace Kronyx.Domain.Schedules;

/// <summary>
/// Regra de dias úteis usada para agendar tarefas: semana útil menos feriados e ausências.
/// O padrão é segunda a sexta; os calendários do projeto/pessoas geram outras regras.
/// </summary>
public class WorkingCalendar
{
    /// <summary>Limite de busca por um dia útil (evita laço infinito em calendários sem dias úteis).</summary>
    private const int MaxScanDays = 3660;

    private readonly Func<DateOnly, bool> _isWorkday;

    public WorkingCalendar(Func<DateOnly, bool> isWorkday) => _isWorkday = isWorkday;

    public static WorkingCalendar Default { get; } = new(d => d.DayOfWeek is not (DayOfWeek.Saturday or DayOfWeek.Sunday));

    /// <summary>Semana útil (bit n = <see cref="DayOfWeek"/> n) e datas bloqueadas (feriados/ausências, inclusive).</summary>
    public static WorkingCalendar Of(int workDays, IEnumerable<(DateOnly Start, DateOnly End)> blocked)
    {
        var ranges = blocked.ToList();
        return new WorkingCalendar(d => (workDays & (1 << (int)d.DayOfWeek)) != 0 && !ranges.Any(r => r.Start <= d && d <= r.End));
    }

    /// <summary>Dia útil para todos os calendários ao mesmo tempo (tarefa com vários recursos).</summary>
    public static WorkingCalendar All(IReadOnlyList<WorkingCalendar> calendars)
        => calendars.Count == 1 ? calendars[0] : new WorkingCalendar(d => calendars.All(c => c.IsWorkday(d)));

    public bool IsWorkday(DateOnly d) => _isWorkday(d);

    /// <summary>O próprio dia, se útil; senão o próximo dia útil.</summary>
    public DateOnly Next(DateOnly d) => Scan(d, 1);

    /// <summary>O próprio dia, se útil; senão o dia útil anterior.</summary>
    public DateOnly Previous(DateOnly d) => Scan(d, -1);

    /// <summary>Avança (n &gt; 0) ou recua (n &lt; 0) n dias úteis a partir de <paramref name="d"/>.</summary>
    public DateOnly AddWorkdays(DateOnly d, int n)
    {
        d = n >= 0 ? Next(d) : Previous(d);
        var step = n >= 0 ? 1 : -1;
        for (var i = 0; i < Math.Abs(n); i++) d = Scan(d.AddDays(step), step);
        return d;
    }

    /// <summary>Quantidade de dias úteis entre as datas, inclusive.</summary>
    public int CountWorkdays(DateOnly from, DateOnly to)
    {
        var count = 0;
        for (var d = from; d <= to; d = d.AddDays(1))
            if (IsWorkday(d)) count++;
        return count;
    }

    private DateOnly Scan(DateOnly d, int step)
    {
        for (var i = 0; i < MaxScanDays; i++, d = d.AddDays(step))
            if (IsWorkday(d)) return d;
        throw new DomainException("Os calendários dos recursos desta tarefa não têm dias úteis em comum.");
    }
}

/// <summary>Calendário de trabalho padrão (segunda a sexta, sem feriados).</summary>
public static class WorkCalendar
{
    public static bool IsWorkday(DateOnly d) => WorkingCalendar.Default.IsWorkday(d);
    public static DateOnly Next(DateOnly d) => WorkingCalendar.Default.Next(d);
    public static DateOnly Previous(DateOnly d) => WorkingCalendar.Default.Previous(d);
    public static DateOnly AddWorkdays(DateOnly d, int n) => WorkingCalendar.Default.AddWorkdays(d, n);
    public static int CountWorkdays(DateOnly from, DateOnly to) => WorkingCalendar.Default.CountWorkdays(from, to);
}

/// <summary>Descobre o calendário de trabalho de uma tarefa a partir dos recursos atribuídos a ela.</summary>
public interface ICalendarResolver
{
    /// <summary>Calendário padrão do projeto (usado em tarefas sem recurso com calendário individual e nos resumos).</summary>
    WorkingCalendar Default { get; }
    /// <summary>Calendário da tarefa: o dos recursos citados que têm calendário individual (todos precisam estar disponíveis).</summary>
    WorkingCalendar For(string resourceNames);
}

public sealed class DefaultCalendarResolver : ICalendarResolver
{
    public static DefaultCalendarResolver Instance { get; } = new();
    public WorkingCalendar Default => WorkingCalendar.Default;
    public WorkingCalendar For(string resourceNames) => WorkingCalendar.Default;
}
