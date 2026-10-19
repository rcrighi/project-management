using Kronyx.Domain.Common;

namespace Kronyx.Domain.Impacts;

public enum ImpactCategory { Scope, Dependency, Resources, Technical, ClientApproval, Requirements, Estimation, External, Other }

public enum ImpactSeverity { Low, Medium, High }

/// <summary>Impacto registrado numa atividade: o motivo de um atraso (ou risco de atraso).</summary>
public class TaskImpact : Entity
{
    public const int MaxDescriptionLength = 1000;
    public const int MaxDelayDays = 3650;
    public const int MaxReasonLength = 60;

    public Guid ProjectId { get; private set; }
    public Guid TaskId { get; private set; }
    public ImpactCategory Category { get; private set; }
    /// <summary>Motivo escolhido do catálogo do projeto; quando preenchido, substitui o nome da categoria na exibição.</summary>
    public string? Reason { get; private set; }
    public ImpactSeverity Severity { get; private set; }
    public string Description { get; private set; } = string.Empty;
    /// <summary>Dias de atraso que o impacto causou (ou deve causar), segundo quem registrou.</summary>
    public int DelayDays { get; private set; }
    public bool Resolved { get; private set; }
    public DateTime CreatedAt { get; private set; } = DateTime.UtcNow;
    public DateTime? ResolvedAt { get; private set; }
    public string CreatedBy { get; private set; } = string.Empty;

    private TaskImpact() { }

    public static TaskImpact Create(Guid projectId, Guid taskId, ImpactCategory category, ImpactSeverity severity, string description, int delayDays, string createdBy, string? reason = null)
    {
        var impact = new TaskImpact { ProjectId = projectId, TaskId = taskId, CreatedBy = (createdBy ?? string.Empty).Trim() };
        impact.Edit(category, severity, description, delayDays, reason);
        return impact;
    }

    public void Edit(ImpactCategory category, ImpactSeverity severity, string description, int delayDays, string? reason = null)
    {
        if (!Enum.IsDefined(category)) throw new DomainException("Categoria de impacto inválida.");
        if (!Enum.IsDefined(severity)) throw new DomainException("Severidade inválida.");
        var text = (description ?? string.Empty).Trim();
        if (text.Length == 0) throw new DomainException("Descreva o impacto.");
        if (text.Length > MaxDescriptionLength) throw new DomainException($"A descrição deve ter no máximo {MaxDescriptionLength} caracteres.");
        if (delayDays is < 0 or > MaxDelayDays) throw new DomainException($"Os dias de atraso devem estar entre 0 e {MaxDelayDays}.");

        var motive = (reason ?? string.Empty).Trim();
        if (motive.Length > MaxReasonLength) throw new DomainException($"O motivo deve ter no máximo {MaxReasonLength} caracteres.");

        Category = category;
        Reason = motive.Length == 0 ? null : motive;
        Severity = severity;
        Description = text;
        DelayDays = delayDays;
    }

    /// <summary>Acompanha a renomeação de um motivo do catálogo.</summary>
    public void RenameReason(string reason) => Reason = reason;

    public void SetResolved(bool resolved, DateTime now)
    {
        if (resolved == Resolved) return;
        Resolved = resolved;
        ResolvedAt = resolved ? now : null;
    }
}
