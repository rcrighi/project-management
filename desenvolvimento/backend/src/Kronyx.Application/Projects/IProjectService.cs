namespace Kronyx.Application.Projects;

public interface IProjectService
{
    Task<PagedResponse<ProjectResponse>> ListAsync(string? search, Guid? groupId, int page, int pageSize, CancellationToken ct = default);
    Task<ProjectResponse> GetAsync(Guid id, CancellationToken ct = default);
    Task<ProjectResponse> CreateAsync(ProjectRequest request, CancellationToken ct = default);
    Task<ProjectResponse> UpdateAsync(Guid id, ProjectRequest request, CancellationToken ct = default);
    /// <summary>
    /// Copia o projeto: cadastro, repositórios, recursos, colunas do board e cronograma (com vínculos e datas deslocadas).
    /// O andamento começa zerado e custos lançados, impactos, comentários e histórico não são copiados.
    /// </summary>
    Task<ProjectResponse> DuplicateAsync(Guid id, DuplicateProjectRequest request, CancellationToken ct = default);
    Task<ProjectResponse> MoveAsync(Guid id, MoveProjectRequest request, CancellationToken ct = default);
    Task DeleteAsync(Guid id, CancellationToken ct = default);

    Task<IReadOnlyList<ProjectGroupResponse>> ListGroupsAsync(CancellationToken ct = default);
    Task<ProjectGroupResponse> CreateGroupAsync(ProjectGroupRequest request, CancellationToken ct = default);
    /// <summary>Só exclui grupos vazios (sem subgrupos e sem projetos), para nunca perder projetos por engano.</summary>
    Task DeleteGroupAsync(Guid id, CancellationToken ct = default);
}
