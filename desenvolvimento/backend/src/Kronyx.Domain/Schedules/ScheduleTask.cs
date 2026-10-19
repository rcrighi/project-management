using Kronyx.Domain.Common;

namespace Kronyx.Domain.Schedules;

public enum DependencyType { FS, SS, FF, SF }

/// <summary>Estado da tarefa no Board (Kanban), como no Azure DevOps.</summary>
public enum BoardStatus { New, Active, Resolved, Closed }

/// <summary>Vínculo de precedência: esta tarefa depende de <see cref="PredecessorId"/>.</summary>
public class TaskDependency(Guid predecessorId, DependencyType type, int lagDays)
{
    public Guid PredecessorId { get; private set; } = predecessorId;
    public DependencyType Type { get; private set; } = type;
    /// <summary>Defasagem em dias úteis (negativa = antecipação).</summary>
    public int LagDays { get; private set; } = lagDays;
}

public class ScheduleTask : Entity
{
    public const int MaxLevel = 8;
    public const int MaxDurationDays = 3650;

    private readonly List<TaskDependency> _dependencies = [];

    public Guid ProjectId { get; private set; }
    public int Position { get; internal set; }
    public int Level { get; internal set; }
    public string Name { get; private set; } = string.Empty;
    /// <summary>Duração em dias úteis; 0 = marco. Em tarefas-resumo é calculada.</summary>
    public int DurationDays { get; internal set; }
    /// <summary>Início desejado (não antes de); o início real pode ser empurrado pelas predecessoras.</summary>
    public DateOnly PlannedStart { get; private set; }
    public DateOnly Start { get; internal set; }
    public DateOnly Finish { get; internal set; }
    public int PercentComplete { get; internal set; }
    /// <summary>Início e término da linha de base (baseline); nulos enquanto a tarefa não foi congelada em nenhuma baseline.</summary>
    public DateOnly? BaselineStart { get; private set; }
    public DateOnly? BaselineFinish { get; private set; }
    public BoardStatus Status { get; private set; } = BoardStatus.New;
    /// <summary>Coluna escolhida no Board; só vale enquanto a coluna ainda representar o <see cref="Status"/>.</summary>
    public Guid? ColumnId { get; private set; }
    public string ResourceNames { get; private set; } = string.Empty;
    public string Notes { get; private set; } = string.Empty;
    public IReadOnlyList<TaskDependency> Dependencies => _dependencies;

    private ScheduleTask() { }

    internal static ScheduleTask Create(Guid projectId, string name, int durationDays, DateOnly plannedStart, int level)
    {
        var task = new ScheduleTask { ProjectId = projectId, Level = level };
        task.EditCore(name, durationDays, plannedStart, 0);
        return task;
    }

    /// <summary>
    /// Cópia para outro bloco ou projeto: mesmos dados, datas desejadas deslocadas em <paramref name="shiftDays"/> dias corridos,
    /// andamento zerado (estado Novo, sem baseline) e sem vínculos (quem copia refaz os vínculos com os novos ids).
    /// </summary>
    internal ScheduleTask CloneFor(Guid projectId, int shiftDays, string? name = null)
    {
        var copy = new ScheduleTask { ProjectId = projectId, Level = Level, ResourceNames = ResourceNames, Notes = Notes };
        copy.EditCore(name ?? Name, DurationDays, PlannedStart.AddDays(shiftDays), 0);
        return copy;
    }

    internal void EditCore(string name, int durationDays, DateOnly plannedStart, int percentComplete)
    {
        if (string.IsNullOrWhiteSpace(name))
            throw new DomainException("O nome da tarefa é obrigatório.");
        if (name.Trim().Length > 200)
            throw new DomainException("O nome da tarefa deve ter no máximo 200 caracteres.");
        if (durationDays is < 0 or > MaxDurationDays)
            throw new DomainException($"A duração deve estar entre 0 e {MaxDurationDays} dias.");
        if (percentComplete is < 0 or > 100)
            throw new DomainException("O percentual concluído deve estar entre 0 e 100.");

        Name = name.Trim();
        DurationDays = durationDays;
        PlannedStart = plannedStart; // o ajuste ao dia útil é feito pelo agendamento, conforme o calendário da tarefa
        PercentComplete = percentComplete;
    }

    /// <summary>
    /// Move a tarefa no Board. Closed = 100% concluído; Resolved = no mínimo 90%; ao sair de Closed o percentual
    /// cai (Resolved 90, Active 50, New 0); voltar para New zera o percentual.
    /// </summary>
    internal void SetStatus(BoardStatus status, Guid? columnId = null)
    {
        if (!Enum.IsDefined(status)) throw new DomainException("Estado inválido.");
        var from = Status;
        Status = status;
        ColumnId = columnId;
        if (status == BoardStatus.Closed) PercentComplete = 100;
        else if (from == BoardStatus.Closed) PercentComplete = status switch { BoardStatus.Resolved => 90, BoardStatus.Active => 50, _ => 0 };
        else if (status == BoardStatus.New) PercentComplete = 0;
        else if (status == BoardStatus.Resolved) PercentComplete = Math.Max(PercentComplete, 90);
    }

    /// <summary>Mantém o estado coerente quando o percentual é editado no cronograma.</summary>
    internal void SyncStatusWithPercent()
    {
        if (PercentComplete == 100) Status = BoardStatus.Closed;
        else if (PercentComplete > 0 && Status is BoardStatus.New or BoardStatus.Closed) Status = BoardStatus.Active;
        else if (PercentComplete == 0 && Status is BoardStatus.Closed or BoardStatus.Resolved) Status = BoardStatus.New;
    }

    internal void SetText(string name, string? resourceNames, string? notes)
    {
        if (string.IsNullOrWhiteSpace(name))
            throw new DomainException("O nome da tarefa é obrigatório.");
        if (name.Trim().Length > 200)
            throw new DomainException("O nome da tarefa deve ter no máximo 200 caracteres.");
        var resources = (resourceNames ?? string.Empty).Trim();
        var text = (notes ?? string.Empty).Trim();
        if (resources.Length > 200) throw new DomainException("Os recursos devem ter no máximo 200 caracteres.");
        if (text.Length > 2000) throw new DomainException("As anotações devem ter no máximo 2000 caracteres.");

        Name = name.Trim();
        ResourceNames = resources;
        Notes = text;
    }

    /// <summary>Troca (ou, com <paramref name="newName"/> nulo, remove) um nome na lista de recursos da tarefa.</summary>
    public bool ReplaceResourceName(string oldName, string? newName)
    {
        var names = ResourceNames.Split([',', ';'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).ToList();
        var changed = false;
        for (var i = names.Count - 1; i >= 0; i--)
        {
            if (!string.Equals(names[i], oldName, StringComparison.OrdinalIgnoreCase)) continue;
            changed = true;
            if (newName is null) names.RemoveAt(i); else names[i] = newName;
        }
        if (changed) ResourceNames = string.Join(", ", names.Distinct(StringComparer.OrdinalIgnoreCase));
        return changed;
    }

    internal void SaveBaseline()
    {
        BaselineStart = Start;
        BaselineFinish = Finish;
    }

    internal void ClearBaseline()
    {
        BaselineStart = null;
        BaselineFinish = null;
    }

    internal void SetDependencies(IEnumerable<TaskDependency> dependencies)
    {
        _dependencies.Clear();
        _dependencies.AddRange(dependencies);
    }

    internal void RemoveDependenciesOn(ICollection<Guid> removedIds)
        => _dependencies.RemoveAll(d => removedIds.Contains(d.PredecessorId));
}
