using Kronyx.Application.Ai;
using Kronyx.Application.Common;
using Kronyx.Domain.Projects;
using Kronyx.Domain.SourceControl;

namespace Kronyx.Application.SourceControl;

public enum VulnerabilitySeverity { Critical, High, Medium, Low }

/// <summary>De onde vêm os alertas: dependências, análise de código, segredos expostos ou o relatório geral do serviço.</summary>
public enum VulnerabilityKind { Dependencies, Code, Secrets, General }

public record SeverityCounts(int Critical, int High, int Medium, int Low)
{
    public static readonly SeverityCounts Empty = new(0, 0, 0, 0);
    public int Total => Critical + High + Medium + Low;

    public static SeverityCounts Of(IEnumerable<SecurityFinding> findings)
    {
        var list = findings as IReadOnlyCollection<SecurityFinding> ?? findings.ToList();
        return new(list.Count(f => f.Severity == VulnerabilitySeverity.Critical), list.Count(f => f.Severity == VulnerabilitySeverity.High),
            list.Count(f => f.Severity == VulnerabilitySeverity.Medium), list.Count(f => f.Severity == VulnerabilitySeverity.Low));
    }

    public static SeverityCounts operator +(SeverityCounts a, SeverityCounts b) => new(a.Critical + b.Critical, a.High + b.High, a.Medium + b.Medium, a.Low + b.Low);
}

/// <summary>Um alerta de segurança em aberto.</summary>
public record SecurityFinding(VulnerabilityKind Kind, VulnerabilitySeverity Severity, string Title, string? Package, string? FixedIn, string? Location, string? Url, DateTime CreatedAt);

public enum VulnerabilitySourceStatus { Ok, Unavailable, Error }

/// <summary>Resultado da leitura de uma fonte de alertas (ex.: Dependabot); <c>Unavailable</c> = recurso desativado ou sem permissão.</summary>
public record VulnerabilitySource(VulnerabilityKind Kind, VulnerabilitySourceStatus Status, string? Message, SeverityCounts Counts, bool Truncated);

public record ScmSecurityScan(IReadOnlyList<VulnerabilitySource> Sources, IReadOnlyList<SecurityFinding> Findings);

/// <summary>Lê os alertas de segurança em aberto de um repositório na API do serviço.</summary>
public interface IScmSecurityClient
{
    /// <summary>Falhas de rede ou de autenticação do serviço inteiro viram <see cref="ScmActivityException"/>.</summary>
    Task<ScmSecurityScan> ScanAsync(ScmConnectionAccess access, RepoLocation repo, CancellationToken ct = default);
}

public enum RepositoryVulnerabilityStatus { Ok, Unavailable, NoConnection, Unsupported, Error }

public record RepositoryVulnerabilityResponse(
    string Name, string Url, ScmProvider? Provider, RepositoryVulnerabilityStatus Status, string? Message, string? ConnectionName,
    SeverityCounts Counts, IReadOnlyList<VulnerabilitySource> Sources, IReadOnlyList<SecurityFinding> TopFindings);

public interface IRepositoryVulnerabilityService
{
    Task<IReadOnlyList<RepositoryVulnerabilityResponse>> GetForProjectAsync(Guid projectId, CancellationToken ct = default);
}

public class RepositoryVulnerabilityService(IProjectRepository projects, IScmConnectionRepository connections, ISecretProtector secrets, IScmSecurityClient client) : IRepositoryVulnerabilityService
{
    private const int TopFindingsPerRepository = 5;

    public async Task<IReadOnlyList<RepositoryVulnerabilityResponse>> GetForProjectAsync(Guid projectId, CancellationToken ct = default)
    {
        var project = await projects.GetByIdAsync(projectId, ct) ?? throw new NotFoundException("Projeto não encontrado.");
        if (project.Repositories.Count == 0) return [];
        var available = (await connections.ListAsync(ct)).Where(c => c.Active && c.EncryptedToken is not null).ToList();
        return await Task.WhenAll(project.Repositories.Select(r => ForRepositoryAsync(r, available, ct)));
    }

    private static string UnavailableMessage(ScmSecurityScan scan)
    {
        var reasons = scan.Sources.Select(s => s.Message).Where(m => !string.IsNullOrEmpty(m)).Distinct().ToList();
        return reasons.Count == 0 ? "Os alertas de segurança não estão disponíveis para este repositório." : "Alertas indisponíveis. " + string.Join(" ", reasons);
    }

    private async Task<RepositoryVulnerabilityResponse> ForRepositoryAsync(CodeRepository repo, IReadOnlyList<ScmConnection> available, CancellationToken ct)
    {
        RepositoryVulnerabilityResponse Result(RepositoryVulnerabilityStatus status, string? message, ScmConnection? c = null, ScmSecurityScan? scan = null)
        {
            var findings = scan?.Findings ?? [];
            var counts = scan is null ? SeverityCounts.Empty : scan.Sources.Aggregate(SeverityCounts.Empty, (sum, s) => sum + s.Counts);
            var top = findings.OrderBy(f => f.Severity).ThenByDescending(f => f.CreatedAt).Take(TopFindingsPerRepository).ToList();
            return new(repo.Name, repo.Url, c?.Provider, status, message, c?.Name, counts, scan?.Sources ?? [], top);
        }

        var location = RepoLocation.Parse(repo.Url);
        if (location is null) return Result(RepositoryVulnerabilityStatus.Error, "Não foi possível interpretar o endereço do repositório.");
        var connection = ScmHosts.Pick(available, location);
        if (connection is null)
            return Result(RepositoryVulnerabilityStatus.NoConnection, $"Nenhuma conexão ativa para {location.Host}. Cadastre-a em Configurações → Repositórios de código.");
        if (connection.Provider is not (ScmProvider.GitHub or ScmProvider.GitLab or ScmProvider.AzureDevOps))
            return Result(RepositoryVulnerabilityStatus.Unsupported, "Este serviço não oferece alertas de segurança por API.", connection);

        try
        {
            var access = new ScmConnectionAccess(connection.Provider, connection.BaseUrl, connection.Username, connection.Organization, secrets.Unprotect(connection.EncryptedToken!));
            var scan = await client.ScanAsync(access, location, ct);
            return scan.Sources.All(s => s.Status == VulnerabilitySourceStatus.Unavailable)
                ? Result(RepositoryVulnerabilityStatus.Unavailable, UnavailableMessage(scan), connection, scan)
                : Result(RepositoryVulnerabilityStatus.Ok, null, connection, scan);
        }
        catch (ScmActivityException e)
        {
            return Result(RepositoryVulnerabilityStatus.Error, e.Message, connection);
        }
    }
}
