namespace Kronyx.Domain.Templates;

public interface IProjectTemplateRepository
{
    Task<IReadOnlyList<ProjectTemplate>> ListAsync(CancellationToken ct = default);
    Task<ProjectTemplate?> GetByIdAsync(Guid id, CancellationToken ct = default);
    Task<bool> NameExistsAsync(string name, CancellationToken ct = default);
    Task AddAsync(ProjectTemplate template, CancellationToken ct = default);
    void Remove(ProjectTemplate template);
    Task SaveChangesAsync(CancellationToken ct = default);
}
