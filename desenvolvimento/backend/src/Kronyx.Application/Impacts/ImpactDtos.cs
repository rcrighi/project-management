using Kronyx.Domain.Impacts;

namespace Kronyx.Application.Impacts;

public record ImpactRequest(ImpactCategory Category, ImpactSeverity Severity, string Description, int DelayDays, string? Reason = null);

public record UpdateImpactRequest(ImpactCategory Category, ImpactSeverity Severity, string Description, int DelayDays, bool Resolved, string? Reason = null);

public record ImpactReasonRequest(string Name);

public record ImpactReasonResponse(Guid Id, string Name);
