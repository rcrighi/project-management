using Kronyx.Domain.Common;
using Kronyx.Domain.Projects;

namespace Kronyx.Domain.Templates;

/// <summary>Modelo de projeto: cadastro básico + conteúdo (cronograma, quadro, recursos e custos) para criar novos projetos.</summary>
public class ProjectTemplate : Entity
{
    public const int MaxNameLength = 150, MaxDescriptionLength = 500;

    public string Name { get; private set; } = string.Empty;
    public string Description { get; private set; } = string.Empty;
    public ProjectType Type { get; private set; }
    public string Version { get; private set; } = string.Empty;
    public decimal PlannedValue { get; private set; }
    public decimal ReturnValue { get; private set; }
    /// <summary>Nome do projeto de onde o modelo foi salvo (informativo).</summary>
    public string SourceProjectName { get; private set; } = string.Empty;
    public string CreatedBy { get; private set; } = string.Empty;
    public DateTime CreatedAt { get; private set; } = DateTime.UtcNow;
    public TemplateContent Content { get; private set; } = TemplateContent.Empty;

    private ProjectTemplate() { }

    public static ProjectTemplate Create(string name, string? description, Project source, string? createdBy, TemplateContent content)
    {
        if (string.IsNullOrWhiteSpace(name)) throw new DomainException("O nome do modelo é obrigatório.");
        if (name.Trim().Length > MaxNameLength) throw new DomainException($"O nome do modelo deve ter no máximo {MaxNameLength} caracteres.");
        var text = (description ?? string.Empty).Trim();
        if (text.Length > MaxDescriptionLength) throw new DomainException($"A descrição deve ter no máximo {MaxDescriptionLength} caracteres.");

        return new ProjectTemplate
        {
            Name = name.Trim(),
            Description = text,
            Type = source.Type,
            Version = source.Version,
            PlannedValue = source.PlannedValue,
            ReturnValue = source.ReturnValue,
            SourceProjectName = source.Name,
            CreatedBy = createdBy ?? string.Empty,
            Content = content,
        };
    }
}
