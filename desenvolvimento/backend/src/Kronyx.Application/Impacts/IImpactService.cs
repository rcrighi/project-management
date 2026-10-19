using Kronyx.Application.Schedules;

namespace Kronyx.Application.Impacts;

/// <summary>Toda operação devolve o cronograma completo (cada tarefa traz os seus impactos).</summary>
public interface IImpactService
{
    Task<ScheduleResponse> AddAsync(Guid projectId, Guid taskId, ImpactRequest request, string author, CancellationToken ct = default);
    Task<ScheduleResponse> UpdateAsync(Guid projectId, Guid impactId, UpdateImpactRequest request, CancellationToken ct = default);
    Task<ScheduleResponse> DeleteAsync(Guid projectId, Guid impactId, CancellationToken ct = default);
    /// <summary>Catálogo de motivos personalizados do projeto (além dos padrão).</summary>
    Task<IReadOnlyList<ImpactReasonResponse>> ListReasonsAsync(Guid projectId, CancellationToken ct = default);
    Task<IReadOnlyList<ImpactReasonResponse>> AddReasonAsync(Guid projectId, ImpactReasonRequest request, CancellationToken ct = default);
    Task<IReadOnlyList<ImpactReasonResponse>> UpdateReasonAsync(Guid projectId, Guid reasonId, ImpactReasonRequest request, CancellationToken ct = default);
    Task<IReadOnlyList<ImpactReasonResponse>> DeleteReasonAsync(Guid projectId, Guid reasonId, CancellationToken ct = default);
}
