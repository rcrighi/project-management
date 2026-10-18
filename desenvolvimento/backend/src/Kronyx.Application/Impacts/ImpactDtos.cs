using Kronyx.Domain.Impacts;

namespace Kronyx.Application.Impacts;

public record ImpactRequest(ImpactCategory Category, ImpactSeverity Severity, string Description, int DelayDays);

public record UpdateImpactRequest(ImpactCategory Category, ImpactSeverity Severity, string Description, int DelayDays, bool Resolved);
