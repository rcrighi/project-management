using Kronyx.Domain.Common;

namespace Kronyx.Domain.Projects;

public class ProjectGroup : Entity
{
    public string Name { get; private set; } = string.Empty;
    public Guid? ParentId { get; private set; }

    private ProjectGroup() { }

    public static ProjectGroup Create(string name, Guid? parentId)
    {
        if (string.IsNullOrWhiteSpace(name))
            throw new DomainException("O nome do grupo é obrigatório.");
        if (name.Trim().Length > 100)
            throw new DomainException("O nome do grupo deve ter no máximo 100 caracteres.");
        return new ProjectGroup { Name = name.Trim(), ParentId = parentId };
    }
}
