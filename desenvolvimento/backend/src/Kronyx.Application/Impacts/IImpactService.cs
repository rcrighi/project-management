using Kronyx.Application.Schedules;

namespace Kronyx.Application.Impacts;

/// <summary>Toda operação devolve o cronograma completo (cada tarefa traz os seus impactos).</summary>
public interface IImpactService
{
    Task<ScheduleResponse> AddAsync(Guid projectId, Guid taskId, ImpactRequest request, string author, CancellationToken ct = default);
    Task<ScheduleResponse> UpdateAsync(Guid projectId, Guid impactId, UpdateImpactRequest request, CancellationToken ct = default);
    Task<ScheduleResponse> DeleteAsync(Guid projectId, Guid impactId, CancellationToken ct = default);
}
