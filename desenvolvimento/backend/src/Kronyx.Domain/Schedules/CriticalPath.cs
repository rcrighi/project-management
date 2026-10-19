namespace Kronyx.Domain.Schedules;

/// <summary>Folga total em dias úteis; a tarefa é crítica quando a folga é zero (atrasá-la atrasa o término do projeto).</summary>
public record TaskSlack(int SlackDays, bool IsCritical);

/// <summary>
/// Método do caminho crítico (CPM). Os inícios/términos mais cedo são os já calculados pelo agendamento;
/// aqui só se faz a passagem para trás (mais tarde) e a folga = início mais tarde − início mais cedo.
/// Tarefas-resumo não são nós: são críticas quando alguma subtarefa é, e a folga é a menor das subtarefas.
/// </summary>
internal static class CriticalPathCalculator
{
    private sealed class Node(ScheduleTask task, int index, Func<DateOnly, int> w)
    {
        public ScheduleTask Task = task;
        public int Index = index;
        public int Es = w(task.Start);
        public int Ef = w(task.Finish);
        /// <summary>Dias úteis do calendário do projeto entre início e término (com calendários de recursos pode exceder a duração).</summary>
        public int Span = Math.Max(w(task.Finish) - w(task.Start), 0);
        public int Ls;
    }

    public static IReadOnlyDictionary<Guid, TaskSlack> Compute(IReadOnlyList<ScheduleTask> tasks, IReadOnlyList<bool> isSummary, WorkingCalendar calendar)
    {
        var result = new Dictionary<Guid, TaskSlack>();
        if (tasks.Count == 0) return result;
        var w = WorkdayIndex(tasks, calendar);

        var leaves = Enumerable.Range(0, tasks.Count).Where(i => !isSummary[i]).Select(i => new Node(tasks[i], i, w)).ToList();
        var byId = leaves.ToDictionary(n => n.Task.Id);
        var projectFinish = leaves.Max(n => n.Ef);
        foreach (var n in leaves) n.Ls = projectFinish - n.Span;

        // Subtarefas (folhas) de cada resumo, para propagar vínculos cujo predecessor é um resumo.
        var leavesOf = new Dictionary<Guid, List<Node>>();
        for (var i = 0; i < tasks.Count; i++)
        {
            if (!isSummary[i]) continue;
            var end = i;
            while (end + 1 < tasks.Count && tasks[end + 1].Level > tasks[i].Level) end++;
            leavesOf[tasks[i].Id] = leaves.Where(n => n.Index > i && n.Index <= end).ToList();
        }

        for (var pass = 0; pass <= leaves.Count + 1; pass++)
        {
            var changed = false;
            foreach (var s in leaves)
            foreach (var d in s.Task.Dependencies)
            {
                // ES_s >= base_p + k, onde base_p é o início (SS) ou o término (FS) da predecessora.
                var fromStart = d.Type is DependencyType.SS or DependencyType.SF;
                var k = d.Type switch
                {
                    DependencyType.FS => d.LagDays + 1,
                    DependencyType.SS => d.LagDays,
                    _ => d.LagDays - s.Span,
                };
                if (byId.TryGetValue(d.PredecessorId, out var p))
                {
                    // Predecessora marco: o sucessor FS pode começar no mesmo dia.
                    if (d.Type == DependencyType.FS && p.Task.DurationDays == 0) k--;
                    changed |= Limit(p, fromStart, s.Ls - k);
                }
                else if (leavesOf.TryGetValue(d.PredecessorId, out var children) && children.Count > 0)
                {
                    // Resumo: o vínculo prende as subtarefas que definem o início/término dele.
                    var edge = fromStart ? children.Min(c => c.Es) : children.Max(c => c.Ef);
                    foreach (var c in children.Where(c => (fromStart ? c.Es : c.Ef) == edge))
                        changed |= Limit(c, fromStart, s.Ls - k);
                }
            }
            if (!changed) break;
        }

        foreach (var n in leaves)
        {
            var slack = Math.Max(n.Ls - n.Es, 0);
            result[n.Task.Id] = new TaskSlack(slack, slack == 0);
        }
        for (var i = 0; i < tasks.Count; i++)
        {
            if (!isSummary[i]) continue;
            var children = leavesOf[tasks[i].Id];
            var slack = children.Count == 0 ? 0 : children.Min(c => result[c.Task.Id].SlackDays);
            result[tasks[i].Id] = new TaskSlack(slack, children.Any(c => result[c.Task.Id].IsCritical));
        }
        return result;
    }

    /// <summary>
    /// Índice de dia útil do calendário do projeto: conta os dias úteis desde o primeiro dia do cronograma. Dias não úteis
    /// (ex.: tarefa de pessoa que trabalha no sábado) ficam no índice do último dia útil anterior.
    /// </summary>
    private static Func<DateOnly, int> WorkdayIndex(IReadOnlyList<ScheduleTask> tasks, WorkingCalendar calendar)
    {
        var first = tasks.Min(t => t.Start);
        var last = tasks.Max(t => t.Finish);
        var index = new Dictionary<DateOnly, int>();
        var count = 0;
        for (var d = first; d <= last; d = d.AddDays(1))
        {
            if (calendar.IsWorkday(d)) count++;
            index[d] = count;
        }
        return d => index[d];
    }

    /// <summary>Restringe o início mais tarde da predecessora; <paramref name="bound"/> vale para o início (SS/SF) ou o término (FS/FF) dela.</summary>
    private static bool Limit(Node p, bool fromStart, int bound)
    {
        var latestStart = fromStart ? bound : bound - p.Span;
        if (latestStart >= p.Ls) return false;
        p.Ls = latestStart;
        return true;
    }
}
