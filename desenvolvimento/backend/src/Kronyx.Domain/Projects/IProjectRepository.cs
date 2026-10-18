namespace Kronyx.Domain.Projects;

public record ProjectPage(IReadOnlyList<Project> Items, int Total);

public interface IProjectRepository
{
    /// <param name="groupIds">Quando informado, restringe aos projetos desses grupos.</param>
    Task<ProjectPage> ListAsync(string? search, IReadOnlyCollection<Guid>? groupIds, int page, int pageSize, CancellationToken ct = default);
    Task<Project?> GetByIdAsync(Guid id, CancellationToken ct = default);
    Task AddAsync(Project project, CancellationToken ct = default);
    void Remove(Project project);

    Task<IReadOnlyList<ProjectGroup>> ListGroupsAsync(CancellationToken ct = default);
    Task<ProjectGroup?> GetGroupAsync(Guid id, CancellationToken ct = default);
    Task AddGroupAsync(ProjectGroup group, CancellationToken ct = default);
    void RemoveGroup(ProjectGroup group);

    Task SaveChangesAsync(CancellationToken ct = default);
}
