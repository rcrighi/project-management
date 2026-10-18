namespace Kronyx.Domain.Resources;

public interface IResourceRepository
{
    Task<Resource?> GetByIdAsync(Guid projectId, Guid id, CancellationToken ct = default);
    Task<Resource?> GetByNameAsync(Guid projectId, string name, CancellationToken ct = default);
    Task<IReadOnlyList<Resource>> ListAsync(Guid projectId, CancellationToken ct = default);
    Task AddAsync(Resource resource, CancellationToken ct = default);
    void Remove(Resource resource);
    Task SaveChangesAsync(CancellationToken ct = default);
}
