using Kronyx.Domain.Common;

namespace Kronyx.Domain.Progress;

/// <summary>Retrato diário do andamento do projeto (um por dia); alimenta o gráfico de evolução do Dashboard.</summary>
public class ProgressSnapshot : Entity
{
    public Guid ProjectId { get; private set; }
    public DateOnly Date { get; private set; }
    public int PercentComplete { get; private set; }
    public int TotalTasks { get; private set; }
    public int DoneTasks { get; private set; }

    private ProgressSnapshot() { }

    public static ProgressSnapshot Create(Guid projectId, DateOnly date, int percentComplete, int totalTasks, int doneTasks)
    {
        var snapshot = new ProgressSnapshot { ProjectId = projectId, Date = date };
        snapshot.Update(percentComplete, totalTasks, doneTasks);
        return snapshot;
    }

    /// <summary>Atualiza os valores do dia; devolve se algo mudou.</summary>
    public bool Update(int percentComplete, int totalTasks, int doneTasks)
    {
        if (percentComplete is < 0 or > 100) throw new DomainException("Percentual inválido.");
        if (totalTasks < 0 || doneTasks < 0 || doneTasks > totalTasks) throw new DomainException("Contagem de tarefas inválida.");

        var changed = PercentComplete != percentComplete || TotalTasks != totalTasks || DoneTasks != doneTasks;
        PercentComplete = percentComplete;
        TotalTasks = totalTasks;
        DoneTasks = doneTasks;
        return changed;
    }
}
