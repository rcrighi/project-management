using Kronyx.Application.Projects;

namespace Kronyx.Application.Templates;

public interface IProjectTemplateService
{
    Task<IReadOnlyList<TemplateResponse>> ListAsync(CancellationToken ct = default);
    /// <summary>Salva como modelo o cronograma, o quadro e/ou os custos de um projeto (conforme escolhido).</summary>
    Task<TemplateResponse> SaveFromProjectAsync(Guid projectId, SaveTemplateRequest request, CancellationToken ct = default);
    Task DeleteAsync(Guid id, CancellationToken ct = default);
    /// <summary>Cria um projeto novo com o conteúdo do modelo; andamento zerado e custos como previstos.</summary>
    Task<ProjectResponse> CreateProjectAsync(Guid templateId, CreateFromTemplateRequest request, CancellationToken ct = default);
}
