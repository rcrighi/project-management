namespace Kronyx.Application.Resources;

public interface IResourceService
{
    Task<ResourceResponse> CreateAsync(Guid projectId, ResourceRequest request, CancellationToken ct = default);
    Task<ResourceResponse> GetAsync(Guid projectId, Guid id, CancellationToken ct = default);
    Task<IReadOnlyList<ResourceResponse>> ListAsync(Guid projectId, CancellationToken ct = default);
    Task<ResourceResponse> UpdateAsync(Guid projectId, Guid id, ResourceRequest request, CancellationToken ct = default);
    Task DeleteAsync(Guid projectId, Guid id, CancellationToken ct = default);
    /// <summary>Cadastra (com valor/hora 0) os nomes ainda inexistentes no projeto; nomes inválidos são ignorados.</summary>
    Task EnsureRegisteredAsync(Guid projectId, IEnumerable<string> names, CancellationToken ct = default);
    Task<ProjectCostResponse> GetProjectCostAsync(Guid projectId, CancellationToken ct = default);
}
