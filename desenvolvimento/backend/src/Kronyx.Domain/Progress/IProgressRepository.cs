namespace Kronyx.Domain.Progress;

public interface IProgressRepository
{
    Task<IReadOnlyList<ProgressSnapshot>> ListAsync(Guid projectId, CancellationToken ct = default);

    /// <summary>Grava (ou atualiza) o retrato do dia. Devolve true se houve alteração pendente de gravação.</summary>
    Task<bool> RecordAsync(Guid projectId, DateOnly date, int percentComplete, int totalTasks, int doneTasks, CancellationToken ct = default);
}
