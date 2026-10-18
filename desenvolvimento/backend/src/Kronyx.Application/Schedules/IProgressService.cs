namespace Kronyx.Application.Schedules;

public interface IProgressService
{
    /// <summary>Histórico diário do andamento (do primeiro dia acompanhado até hoje).</summary>
    Task<IReadOnlyList<ProgressPointResponse>> HistoryAsync(Guid projectId, CancellationToken ct = default);
}
