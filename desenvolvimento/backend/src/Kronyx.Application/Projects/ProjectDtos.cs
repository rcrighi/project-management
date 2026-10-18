using Kronyx.Domain.Projects;

namespace Kronyx.Application.Projects;

public record CodeRepositoryRequest(string? Name, string? Url, string? Branch);
public record CodeRepositoryResponse(string Name, string Url, string Branch, RepositoryProvider Provider)
{
    public static CodeRepositoryResponse From(CodeRepository r) => new(r.Name, r.Url, r.Branch, r.Provider);
}

/// <param name="Repositories">Nulo mantém os repositórios atuais; uma lista (mesmo vazia) os substitui.</param>
public record ProjectRequest(string Name, ProjectType Type, string? Version, ProjectStatus Status, Guid? GroupId, decimal PlannedValue = 0, decimal ReturnValue = 0, IReadOnlyList<CodeRepositoryRequest>? Repositories = null);
/// <param name="Name">Nulo usa o nome do original + " (cópia)".</param>
/// <param name="ShiftDays">Dias corridos somados às datas do cronograma copiado (negativo = antecipa); 0 mantém as datas.</param>
public record DuplicateProjectRequest(string? Name = null, int ShiftDays = 0);
public record MoveProjectRequest(Guid? GroupId);

public record ProjectResponse(Guid Id, string Name, ProjectType Type, string Version, ProjectStatus Status, Guid? GroupId, string? GroupName, DateTime CreatedAt, decimal PlannedValue, decimal ReturnValue, IReadOnlyList<CodeRepositoryResponse> Repositories)
{
    public static ProjectResponse From(Project p, IReadOnlyDictionary<Guid, string> groupNames)
        => new(p.Id, p.Name, p.Type, p.Version, p.Status, p.GroupId,
            p.GroupId is { } g && groupNames.TryGetValue(g, out var n) ? n : null, p.CreatedAt, p.PlannedValue, p.ReturnValue,
            p.Repositories.Select(CodeRepositoryResponse.From).ToList());
}

public record PagedResponse<T>(IReadOnlyList<T> Items, int Total, int Page, int PageSize);

public record ProjectGroupRequest(string Name, Guid? ParentId);
public record ProjectGroupResponse(Guid Id, string Name, Guid? ParentId)
{
    public static ProjectGroupResponse From(ProjectGroup g) => new(g.Id, g.Name, g.ParentId);
}
