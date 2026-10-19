using Kronyx.Domain.Common;

namespace Kronyx.Domain.Impacts;

/// <summary>Motivo de impacto cadastrado no projeto, oferecido além dos motivos padrão.</summary>
public class ImpactReason : Entity
{
    public Guid ProjectId { get; private set; }
    public string Name { get; private set; } = string.Empty;

    private ImpactReason() { }

    public static ImpactReason Create(Guid projectId, string name)
    {
        var reason = new ImpactReason { ProjectId = projectId };
        reason.Rename(name);
        return reason;
    }

    public void Rename(string name)
    {
        var text = (name ?? string.Empty).Trim();
        if (text.Length == 0) throw new DomainException("Informe o nome do motivo.");
        if (text.Length > TaskImpact.MaxReasonLength) throw new DomainException($"O motivo deve ter no máximo {TaskImpact.MaxReasonLength} caracteres.");
        Name = text;
    }
}
