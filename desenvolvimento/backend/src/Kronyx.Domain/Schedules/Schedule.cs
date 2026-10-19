using Kronyx.Domain.Common;

namespace Kronyx.Domain.Schedules;

public record TaskEdit(
    string Name, int DurationDays, DateOnly Start, int PercentComplete,
    string? ResourceNames, string? Notes, IReadOnlyList<TaskDependency> Predecessors);

public enum MoveDirection { Up, Down }

/// <summary>
/// Cronograma de um projeto: lista ordenada de tarefas com hierarquia (nível), dependências e
/// agendamento automático (como no Microsoft Project).
/// </summary>
public class Schedule
{
    private readonly List<ScheduleTask> _tasks;
    private readonly List<ScheduleTask> _added = [];
    private readonly List<ScheduleTask> _removed = [];
    private HashSet<Guid> _summaryIds = [];
    private readonly ICalendarResolver _calendars;

    public Guid ProjectId { get; }
    public IReadOnlyList<ScheduleTask> Tasks => _tasks;
    public IReadOnlyList<ScheduleTask> Added => _added;
    public IReadOnlyList<ScheduleTask> Removed => _removed;

    /// <param name="calendars">Calendários de trabalho do projeto e dos recursos; sem eles vale segunda a sexta.</param>
    public Schedule(Guid projectId, IEnumerable<ScheduleTask> tasks, ICalendarResolver? calendars = null)
    {
        ProjectId = projectId;
        _calendars = calendars ?? DefaultCalendarResolver.Instance;
        _tasks = tasks.OrderBy(t => t.Position).ToList();
    }

    public bool IsSummary(int index) => index + 1 < _tasks.Count && _tasks[index + 1].Level > _tasks[index].Level;

    public bool IsSummary(ScheduleTask task) => IsSummary(_tasks.IndexOf(task));

    /// <summary>Insere uma tarefa logo após o bloco (tarefa + subtarefas) da tarefa indicada, no mesmo nível.</summary>
    public ScheduleTask AddTask(Guid? afterTaskId, string? name, int durationDays, DateOnly start)
    {
        var level = 0;
        var insertAt = _tasks.Count;
        if (afterTaskId is { } id)
        {
            var idx = IndexOf(id);
            level = _tasks[idx].Level;
            insertAt = BlockEnd(idx) + 1;
        }

        var task = ScheduleTask.Create(ProjectId, string.IsNullOrWhiteSpace(name) ? "Nova tarefa" : name, durationDays, start, level);
        _tasks.Insert(insertAt, task);
        _added.Add(task);
        Recalculate();
        return task;
    }

    public const int MaxShiftDays = 3650;

    /// <summary>
    /// Duplica a tarefa com todas as subtarefas, logo após o bloco original. As datas desejadas são deslocadas em
    /// <paramref name="shiftDays"/> dias corridos; vínculos entre tarefas do bloco são refeitos na cópia e os vínculos
    /// com tarefas de fora são mantidos. O andamento da cópia começa zerado.
    /// </summary>
    public ScheduleTask DuplicateTask(Guid id, int shiftDays)
    {
        ValidateShift(shiftDays);
        var idx = IndexOf(id);
        var end = BlockEnd(idx);
        var copies = CloneBlock(_tasks.GetRange(idx, end - idx + 1), ProjectId, shiftDays, keepExternalDependencies: true);
        _tasks.InsertRange(end + 1, copies);
        _added.AddRange(copies);
        Recalculate();
        return copies[0];
    }

    /// <summary>Cópia completa do cronograma para outro projeto (mesma estrutura, vínculos e recursos; andamento zerado).</summary>
    public static Schedule CopyOf(Guid projectId, IEnumerable<ScheduleTask> source, int shiftDays)
    {
        ValidateShift(shiftDays);
        var copies = CloneBlock(source.OrderBy(t => t.Position).ToList(), projectId, shiftDays, keepExternalDependencies: false, renameFirst: false);
        var schedule = new Schedule(projectId, []);
        schedule._tasks.AddRange(copies);
        schedule._added.AddRange(copies);
        schedule.Recalculate();
        return schedule;
    }

    /// <summary>Cronograma novo a partir de dados de um modelo, com a primeira tarefa começando em <paramref name="start"/>.</summary>
    public static Schedule FromTemplate(Guid projectId, IReadOnlyList<Templates.TemplateTask> source, DateOnly start)
    {
        var tasks = source.Select(t =>
        {
            var task = ScheduleTask.Create(projectId, t.Name, t.DurationDays, start.AddDays(t.StartOffsetDays), Math.Clamp(t.Level, 0, ScheduleTask.MaxLevel));
            task.SetText(t.Name, t.ResourceNames, t.Notes);
            return task;
        }).ToList();
        for (var i = 0; i < tasks.Count; i++)
            tasks[i].SetDependencies(source[i].Dependencies
                .Where(d => d.Predecessor >= 0 && d.Predecessor < tasks.Count && d.Predecessor != i)
                .Select(d => new TaskDependency(tasks[d.Predecessor].Id, d.Type, d.LagDays)));
        var schedule = new Schedule(projectId, []);
        schedule._tasks.AddRange(tasks);
        schedule._added.AddRange(tasks);
        schedule.Recalculate();
        return schedule;
    }

    private static void ValidateShift(int shiftDays)
    {
        if (Math.Abs(shiftDays) > MaxShiftDays)
            throw new DomainException($"O deslocamento de datas deve estar entre -{MaxShiftDays} e {MaxShiftDays} dias.");
    }

    private static List<ScheduleTask> CloneBlock(IReadOnlyList<ScheduleTask> block, Guid projectId, int shiftDays, bool keepExternalDependencies, bool renameFirst = true)
    {
        var copies = block.Select((t, i) => t.CloneFor(projectId, shiftDays, renameFirst && i == 0 ? CopyName(t.Name) : null)).ToList();
        var map = block.Zip(copies, (original, copy) => (original.Id, copy)).ToDictionary(x => x.Id, x => x.copy.Id);
        for (var i = 0; i < block.Count; i++)
        {
            var deps = block[i].Dependencies
                .Where(d => keepExternalDependencies || map.ContainsKey(d.PredecessorId))
                .Select(d => new TaskDependency(map.GetValueOrDefault(d.PredecessorId, d.PredecessorId), d.Type, d.LagDays));
            copies[i].SetDependencies(deps);
        }
        return copies;
    }

    private static string CopyName(string name)
    {
        const string suffix = " (cópia)";
        return (name.Length + suffix.Length > 200 ? name[..(200 - suffix.Length)] : name) + suffix;
    }

    public void UpdateTask(Guid id, TaskEdit edit)
    {
        var idx = IndexOf(id);
        var task = _tasks[idx];

        if (IsSummary(idx))
        {
            // Datas, duração, % e predecessoras de tarefas-resumo são calculados a partir das subtarefas.
            task.SetText(edit.Name, edit.ResourceNames, edit.Notes);
        }
        else
        {
            ValidateDependencies(task, edit.Predecessors);
            var percentBefore = task.PercentComplete;
            task.EditCore(edit.Name, edit.DurationDays, edit.Start, edit.PercentComplete);
            if (task.PercentComplete != percentBefore) task.SyncStatusWithPercent();
            task.SetText(edit.Name, edit.ResourceNames, edit.Notes);
            task.SetDependencies(edit.Predecessors);
        }
        Recalculate();
    }

    /// <summary>Altera o estado no Board; só tarefas-folha têm estado (resumos são calculados).</summary>
    public void SetStatus(Guid id, BoardStatus status, Guid? columnId = null)
    {
        var idx = IndexOf(id);
        if (IsSummary(idx))
            throw new DomainException("Tarefas-resumo não têm estado: ele é calculado a partir das subtarefas.");
        _tasks[idx].SetStatus(status, columnId);
        Recalculate();
    }

    /// <summary>Reposiciona tarefas-folha no Board quando a configuração de colunas muda.</summary>
    public void ApplyBoardChange(Func<ScheduleTask, (BoardStatus Status, Guid ColumnId)?> decide)
    {
        for (var i = 0; i < _tasks.Count; i++)
        {
            if (IsSummary(i)) continue;
            if (decide(_tasks[i]) is { } target) _tasks[i].SetStatus(target.Status, target.ColumnId);
        }
        Recalculate();
    }

    /// <summary>Remove a tarefa e todas as suas subtarefas, limpando vínculos que apontavam para elas.</summary>
    public void RemoveTask(Guid id)
    {
        var idx = IndexOf(id);
        var block = _tasks.GetRange(idx, BlockEnd(idx) - idx + 1);
        var ids = block.Select(t => t.Id).ToHashSet();
        _tasks.RemoveRange(idx, block.Count);
        _removed.AddRange(block);
        foreach (var t in _tasks) t.RemoveDependenciesOn(ids);
        Recalculate();
    }

    public void Indent(Guid id)
    {
        var idx = IndexOf(id);
        if (idx == 0 || _tasks[idx].Level > _tasks[idx - 1].Level)
            throw new DomainException("Não é possível recuar esta tarefa: ela precisa ficar logo abaixo de uma tarefa do mesmo nível ou superior.");
        var end = BlockEnd(idx);
        if (_tasks.Skip(idx).Take(end - idx + 1).Max(t => t.Level) + 1 > ScheduleTask.MaxLevel)
            throw new DomainException($"O nível máximo de hierarquia é {ScheduleTask.MaxLevel}.");
        ShiftLevel(idx, end, +1);
        Recalculate();
    }

    public void Outdent(Guid id)
    {
        var idx = IndexOf(id);
        if (_tasks[idx].Level == 0)
            throw new DomainException("A tarefa já está no nível mais alto.");
        ShiftLevel(idx, BlockEnd(idx), -1);
        Recalculate();
    }

    /// <summary>Troca o bloco da tarefa com o do irmão anterior/seguinte (mesmo nível e mesmo pai).</summary>
    public void Move(Guid id, MoveDirection direction)
    {
        var idx = IndexOf(id);
        var level = _tasks[idx].Level;
        var end = BlockEnd(idx);

        if (direction == MoveDirection.Down)
        {
            if (end + 1 >= _tasks.Count || _tasks[end + 1].Level != level)
                throw new DomainException("A tarefa já é a última do seu nível.");
            var nextEnd = BlockEnd(end + 1);
            var next = _tasks.GetRange(end + 1, nextEnd - end);
            _tasks.RemoveRange(end + 1, next.Count);
            _tasks.InsertRange(idx, next);
        }
        else
        {
            var prev = -1;
            for (var j = idx - 1; j >= 0; j--)
            {
                if (_tasks[j].Level < level) break;
                if (_tasks[j].Level == level) { prev = j; break; }
            }
            if (prev < 0) throw new DomainException("A tarefa já é a primeira do seu nível.");
            var block = _tasks.GetRange(idx, end - idx + 1);
            _tasks.RemoveRange(idx, block.Count);
            _tasks.InsertRange(prev, block);
        }
        Recalculate();
    }

    /// <summary>Congela as datas atuais de todas as tarefas como baseline (substitui a anterior).</summary>
    public void SaveBaseline()
    {
        if (_tasks.Count == 0) throw new DomainException("Adicione tarefas antes de salvar a baseline.");
        foreach (var t in _tasks) t.SaveBaseline();
    }

    public void ClearBaseline()
    {
        foreach (var t in _tasks) t.ClearBaseline();
    }

    public bool HasBaseline => _tasks.Any(t => t.BaselineStart is not null);

    /// <summary>Folga e criticidade de cada tarefa (método do caminho crítico, em dias úteis).</summary>
    public IReadOnlyDictionary<Guid, TaskSlack> CriticalPath()
        => CriticalPathCalculator.Compute(_tasks, Enumerable.Range(0, _tasks.Count).Select(IsSummary).ToList(), _calendars.Default);

    /// <summary>Renumera posições e recalcula datas, durações e percentuais de todas as tarefas.</summary>
    public void Recalculate()
    {
        for (var i = 0; i < _tasks.Count; i++) _tasks[i].Position = i;
        var byId = _tasks.ToDictionary(t => t.Id);
        var summaries = Enumerable.Range(0, _tasks.Count).Where(IsSummary).ToHashSet();
        _summaryIds = summaries.Select(i => _tasks[i].Id).ToHashSet();
        // Tarefas-resumo não têm predecessoras próprias (as datas vêm das subtarefas).
        foreach (var i in summaries) _tasks[i].SetDependencies([]);

        // Um vínculo entre uma subtarefa e o seu próprio resumo nunca se resolve.
        for (var i = 0; i < _tasks.Count; i++)
            foreach (var d in _tasks[i].Dependencies)
            {
                var p = _tasks.FindIndex(t => t.Id == d.PredecessorId);
                if (p >= 0 && p < i && BlockEnd(p) >= i)
                    throw new DomainException($"A tarefa \"{_tasks[i].Name}\" não pode depender do seu próprio resumo \"{_tasks[p].Name}\". Remova o vínculo antes de recuar.");
            }

        for (var pass = 0; pass <= _tasks.Count + 1; pass++)
        {
            var changed = false;
            for (var i = 0; i < _tasks.Count; i++)
                if (!summaries.Contains(i)) changed |= ScheduleLeaf(_tasks[i], byId);
            // Resumos de trás para a frente: os aninhados são calculados antes dos que os contêm.
            for (var i = _tasks.Count - 1; i >= 0; i--)
                if (summaries.Contains(i)) changed |= RollUp(i);
            if (!changed) return;
        }
        throw new DomainException("Dependência circular detectada entre as tarefas.");
    }

    private bool ScheduleLeaf(ScheduleTask t, Dictionary<Guid, ScheduleTask> byId)
    {
        var dur = t.DurationDays;
        var cal = _calendars.For(t.ResourceNames);
        var start = cal.Next(t.PlannedStart);

        foreach (var d in t.Dependencies)
        {
            var p = byId[d.PredecessorId];
            var candidate = d.Type switch
            {
                DependencyType.FS => cal.AddWorkdays(
                    p.DurationDays == 0 && !_summaryIds.Contains(p.Id) ? p.Finish : cal.Next(p.Finish.AddDays(1)), d.LagDays),
                DependencyType.SS => cal.AddWorkdays(p.Start, d.LagDays),
                DependencyType.FF => StartForFinish(cal, cal.AddWorkdays(p.Finish, d.LagDays), dur),
                _ => StartForFinish(cal, cal.AddWorkdays(p.Start, d.LagDays), dur),
            };
            if (candidate > start) start = candidate;
        }

        var finish = dur == 0 ? start : cal.AddWorkdays(start, dur - 1);
        var changed = start != t.Start || finish != t.Finish;
        t.Start = start;
        t.Finish = finish;
        return changed;
    }

    private static DateOnly StartForFinish(WorkingCalendar cal, DateOnly finish, int dur)
        => dur == 0 ? cal.Next(finish) : cal.AddWorkdays(cal.Previous(finish), -(dur - 1));

    private bool RollUp(int index)
    {
        var summary = _tasks[index];
        var children = ChildrenOf(index);
        var start = children.Min(c => c.Start);
        var finish = children.Max(c => c.Finish);
        var duration = _calendars.Default.CountWorkdays(start, finish);
        var weight = children.Sum(c => c.DurationDays);
        var percent = weight == 0
            ? (int)Math.Round(children.Average(c => c.PercentComplete))
            : (int)Math.Round(children.Sum(c => (double)c.DurationDays * c.PercentComplete) / weight);

        var changed = start != summary.Start || finish != summary.Finish || duration != summary.DurationDays || percent != summary.PercentComplete;
        summary.Start = start;
        summary.Finish = finish;
        summary.DurationDays = duration;
        summary.PercentComplete = percent;
        return changed;
    }

    private List<ScheduleTask> ChildrenOf(int summaryIndex)
    {
        var level = _tasks[summaryIndex].Level;
        var result = new List<ScheduleTask>();
        for (var i = summaryIndex + 1; i < _tasks.Count && _tasks[i].Level > level; i++)
            if (_tasks[i].Level == level + 1) result.Add(_tasks[i]);
        return result;
    }

    private void ValidateDependencies(ScheduleTask task, IReadOnlyList<TaskDependency> predecessors)
    {
        var seen = new HashSet<Guid>();
        foreach (var d in predecessors)
        {
            var pred = _tasks.FirstOrDefault(t => t.Id == d.PredecessorId)
                ?? throw new DomainException("Predecessora não encontrada neste cronograma.");
            if (pred.Id == task.Id) throw new DomainException("Uma tarefa não pode ser predecessora de si mesma.");
            if (!Enum.IsDefined(d.Type)) throw new DomainException("Tipo de vínculo inválido.");
            if (d.LagDays is < -365 or > 365) throw new DomainException("A defasagem deve estar entre -365 e 365 dias.");
            if (!seen.Add(d.PredecessorId)) throw new DomainException("Predecessora repetida.");
        }
    }

    private void ShiftLevel(int from, int to, int delta)
    {
        for (var i = from; i <= to; i++) _tasks[i].Level += delta;
    }

    private int IndexOf(Guid id)
    {
        var idx = _tasks.FindIndex(t => t.Id == id);
        return idx >= 0 ? idx : throw new DomainException("Tarefa não encontrada neste cronograma.");
    }

    /// <summary>Índice da última subtarefa do bloco que começa em <paramref name="index"/>.</summary>
    private int BlockEnd(int index)
    {
        var end = index;
        while (end + 1 < _tasks.Count && _tasks[end + 1].Level > _tasks[index].Level) end++;
        return end;
    }
}
