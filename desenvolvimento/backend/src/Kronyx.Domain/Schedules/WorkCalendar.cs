namespace Kronyx.Domain.Schedules;

/// <summary>Calendário de trabalho: segunda a sexta (feriados não são considerados).</summary>
public static class WorkCalendar
{
    public static bool IsWorkday(DateOnly d) => d.DayOfWeek is not (DayOfWeek.Saturday or DayOfWeek.Sunday);

    /// <summary>O próprio dia, se útil; senão o próximo dia útil.</summary>
    public static DateOnly Next(DateOnly d)
    {
        while (!IsWorkday(d)) d = d.AddDays(1);
        return d;
    }

    /// <summary>O próprio dia, se útil; senão o dia útil anterior.</summary>
    public static DateOnly Previous(DateOnly d)
    {
        while (!IsWorkday(d)) d = d.AddDays(-1);
        return d;
    }

    /// <summary>Avança (n &gt; 0) ou recua (n &lt; 0) n dias úteis a partir de <paramref name="d"/>.</summary>
    public static DateOnly AddWorkdays(DateOnly d, int n)
    {
        d = n >= 0 ? Next(d) : Previous(d);
        var step = n >= 0 ? 1 : -1;
        for (var i = 0; i < Math.Abs(n); i++)
        {
            do d = d.AddDays(step); while (!IsWorkday(d));
        }
        return d;
    }

    /// <summary>Quantidade de dias úteis entre as datas, inclusive.</summary>
    public static int CountWorkdays(DateOnly from, DateOnly to)
    {
        var count = 0;
        for (var d = from; d <= to; d = d.AddDays(1))
            if (IsWorkday(d)) count++;
        return count;
    }
}
