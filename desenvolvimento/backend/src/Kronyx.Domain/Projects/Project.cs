using Kronyx.Domain.Common;

namespace Kronyx.Domain.Projects;

public class Project : Entity
{
    public string Name { get; private set; } = string.Empty;
    public ProjectType Type { get; private set; }
    public string Version { get; private set; } = string.Empty;
    public ProjectStatus Status { get; private set; } = ProjectStatus.Planned;
    public Guid? GroupId { get; private set; }
    /// <summary>Valor esperado a ser gasto no projeto (orçamento).</summary>
    public decimal PlannedValue { get; private set; }
    /// <summary>Valor de retorno do projeto (quanto ele economiza ou gera), para medir o ganho.</summary>
    public decimal ReturnValue { get; private set; }
    /// <summary>Repositórios de código do projeto.</summary>
    public List<CodeRepository> Repositories { get; private set; } = [];
    public DateTime CreatedAt { get; private set; } = DateTime.UtcNow;

    private Project() { }

    public static Project Create(string name, ProjectType type, string? version, ProjectStatus status, Guid? groupId, decimal plannedValue = 0, decimal returnValue = 0, IEnumerable<CodeRepository>? repositories = null)
    {
        var project = new Project { CreatedAt = DateTime.UtcNow };
        project.Update(name, type, version, status, groupId, plannedValue, returnValue, repositories);
        return project;
    }

    public const decimal MaxValue = 1_000_000_000m;

    /// <param name="repositories">Nulo mantém os repositórios atuais; uma lista (mesmo vazia) os substitui.</param>
    public void Update(string name, ProjectType type, string? version, ProjectStatus status, Guid? groupId, decimal plannedValue = 0, decimal returnValue = 0, IEnumerable<CodeRepository>? repositories = null)
    {
        if (string.IsNullOrWhiteSpace(name))
            throw new DomainException("O nome do projeto é obrigatório.");
        if (name.Trim().Length > 200)
            throw new DomainException("O nome do projeto deve ter no máximo 200 caracteres.");
        if (!Enum.IsDefined(type)) throw new DomainException("Tipo de projeto inválido.");
        if (!Enum.IsDefined(status)) throw new DomainException("Situação inválida.");
        var v = (version ?? string.Empty).Trim();
        if (v.Length > 50) throw new DomainException("A versão deve ter no máximo 50 caracteres.");

        if (plannedValue < 0 || plannedValue > MaxValue) throw new DomainException("O valor planejado deve estar entre 0 e 1.000.000.000.");
        if (returnValue < 0 || returnValue > MaxValue) throw new DomainException("O valor de retorno deve estar entre 0 e 1.000.000.000.");

        Name = name.Trim();
        PlannedValue = Math.Round(plannedValue, 2);
        ReturnValue = Math.Round(returnValue, 2);
        Type = type;
        Version = v;
        Status = status;
        GroupId = groupId;
        if (repositories is not null) Repositories = repositories.ToList();
    }

    public void MoveToGroup(Guid? groupId) => GroupId = groupId;
}
