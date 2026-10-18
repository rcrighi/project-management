using System.Net;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using Kronyx.Application.SourceControl;
using Kronyx.Domain.SourceControl;
using static Kronyx.Infrastructure.SourceControl.ScmJson;

namespace Kronyx.Infrastructure.SourceControl;

/// <summary>Lê os alertas de segurança em aberto na API de cada serviço (GitHub, GitLab e Azure DevOps).</summary>
public class HttpScmSecurityClient : IScmSecurityClient
{
    private static readonly HttpClient Http = new() { Timeout = Timeout.InfiniteTimeSpan };
    private const int PageSize = 100;
    private const int MaxPages = 5;

    public Task<ScmSecurityScan> ScanAsync(ScmConnectionAccess a, RepoLocation repo, CancellationToken ct = default)
        => a.Provider switch
        {
            ScmProvider.GitHub => GitHubAsync(a, repo, ct),
            ScmProvider.GitLab => GitLabAsync(a, repo, ct),
            ScmProvider.AzureDevOps => AzureAsync(a, repo, ct),
            _ => throw new ScmActivityException("Este serviço não oferece alertas de segurança por API."),
        };

    // ---- GitHub: Dependabot (dependências), code scanning (código) e secret scanning (segredos) ----
    private async Task<ScmSecurityScan> GitHubAsync(ScmConnectionAccess a, RepoLocation repo, CancellationToken ct)
    {
        if (repo.Segments.Count < 2) throw new ScmActivityException("O endereço do repositório precisa ter o formato servidor/dono/repositório.");
        var root = $"{ScmApiRoots.GitHub(a.BaseUrl)}/repos/{Uri.EscapeDataString(repo.Segments[0])}/{Uri.EscapeDataString(repo.Segments[1])}";
        var auth = new AuthenticationHeaderValue("Bearer", a.Token);

        var dependabot = ReadAsync(VulnerabilityKind.Dependencies, $"{root}/dependabot/alerts?state=open", auth, ct, "Dependabot desativado ou token sem permissão (Dependabot alerts: Read).", item =>
        {
            var advisory = Obj(item, "security_advisory");
            var vulnerability = Obj(item, "security_vulnerability");
            return new SecurityFinding(VulnerabilityKind.Dependencies, Severity(Str(advisory, "severity")), Str(advisory, "summary") ?? "Dependência vulnerável",
                Str(Obj(Obj(item, "dependency"), "package"), "name"), Str(Obj(vulnerability, "first_patched_version"), "identifier"),
                Str(Obj(item, "dependency"), "manifest_path"), Str(item, "html_url"), Date(item, "created_at"));
        });
        var code = ReadAsync(VulnerabilityKind.Code, $"{root}/code-scanning/alerts?state=open", auth, ct, "Code scanning não configurado ou token sem permissão (Code scanning alerts: Read).", item =>
        {
            var rule = Obj(item, "rule");
            var severity = Str(rule, "security_severity_level") ?? Str(rule, "severity");
            return new SecurityFinding(VulnerabilityKind.Code, CodeSeverity(severity), Str(rule, "description") ?? Str(rule, "name") ?? "Alerta de código",
                null, null, Str(Obj(Obj(item, "most_recent_instance"), "location"), "path"), Str(item, "html_url"), Date(item, "created_at"));
        });
        // segredos expostos não têm severidade: credenciais vazadas são tratadas como críticas
        var secrets = ReadAsync(VulnerabilityKind.Secrets, $"{root}/secret-scanning/alerts?state=open", auth, ct, "Secret scanning desativado ou token sem permissão (Secret scanning alerts: Read).", item =>
            new SecurityFinding(VulnerabilityKind.Secrets, VulnerabilitySeverity.Critical, Str(item, "secret_type_display_name") ?? Str(item, "secret_type") ?? "Segredo exposto",
                null, null, null, Str(item, "html_url"), Date(item, "created_at")));

        return Combine(await Task.WhenAll(dependabot, code, secrets));
    }

    // ---- GitLab: relatório de vulnerabilidades (planos Premium/Ultimate) ----
    private async Task<ScmSecurityScan> GitLabAsync(ScmConnectionAccess a, RepoLocation repo, CancellationToken ct)
    {
        var root = $"{ScmApiRoots.GitLab(a.BaseUrl)}/projects/{Uri.EscapeDataString(repo.Path)}";
        var auth = new AuthenticationHeaderValue("Bearer", a.Token);
        var report = await ReadAsync(VulnerabilityKind.General, $"{root}/vulnerabilities?state=detected&state=confirmed", auth, ct,
            "Relatório de vulnerabilidades indisponível: exige GitLab Premium/Ultimate e token com escopo read_api.", item =>
                new SecurityFinding(Kind(Str(item, "report_type")), Severity(Str(item, "severity")), Str(item, "title") ?? "Vulnerabilidade",
                    null, null, null, Str(item, "web_url") ?? Str(item, "url"), Date(item, "created_at")),
            Paging.PageNumber);
        return Combine([report]);
    }

    private static VulnerabilityKind Kind(string? reportType) => reportType switch
    {
        "dependency_scanning" or "container_scanning" => VulnerabilityKind.Dependencies,
        "secret_detection" => VulnerabilityKind.Secrets,
        "sast" or "dast" or "api_fuzzing" or "coverage_fuzzing" => VulnerabilityKind.Code,
        _ => VulnerabilityKind.General,
    };

    // ---- Azure DevOps: GitHub Advanced Security for Azure DevOps ----
    private async Task<ScmSecurityScan> AzureAsync(ScmConnectionAccess a, RepoLocation repo, CancellationToken ct)
    {
        var (org, project, name) = AzureParts(repo) ?? throw new ScmActivityException("Endereço do Azure DevOps não reconhecido. Use https://dev.azure.com/organização/projeto/_git/repositório.");
        var host = ScmApiRoots.AzureDevOps(a.BaseUrl).Replace("https://dev.azure.com", "https://advsec.dev.azure.com", StringComparison.OrdinalIgnoreCase);
        var url = $"{host}/{Uri.EscapeDataString(org)}/{Uri.EscapeDataString(project)}/_apis/alert/repositories/{Uri.EscapeDataString(name)}/alerts?criteria.states=active&top=100&api-version=7.2-preview.1";
        var auth = new AuthenticationHeaderValue("Basic", Convert.ToBase64String(Encoding.UTF8.GetBytes($":{a.Token}")));
        var alerts = await ReadAsync(VulnerabilityKind.General, url, auth, ct, "Advanced Security não habilitado neste repositório ou token sem o escopo Advanced Security (read).", item =>
            new SecurityFinding(Str(item, "alertType") switch { "dependency" => VulnerabilityKind.Dependencies, "secret" => VulnerabilityKind.Secrets, "code" => VulnerabilityKind.Code, _ => VulnerabilityKind.General },
                Severity(Str(item, "severity")), Str(item, "title") ?? "Alerta de segurança", null, null, null, null, Date(item, "firstSeenDate")),
            Paging.Single, arrayProperty: "value");
        return Combine([alerts]);
    }

    private static (string Org, string Project, string Repo)? AzureParts(RepoLocation repo)
    {
        var s = repo.Segments;
        if (repo.Host == "ssh.dev.azure.com" && s.Count >= 4 && s[0] == "v3") return (s[1], s[2], s[3]);
        if (repo.Host == "dev.azure.com" && s.Count >= 4 && s[2] == "_git") return (s[0], s[1], s[3]);
        if (repo.Host.EndsWith(".visualstudio.com", StringComparison.OrdinalIgnoreCase))
        {
            var org = repo.Host[..repo.Host.IndexOf('.')];
            var git = s.ToList().IndexOf("_git");
            if (git >= 1 && git + 1 < s.Count) return (org, s[git - 1], s[git + 1]);
        }
        return null;
    }

    // ---- leitura paginada de uma fonte ----

    private sealed record Read(VulnerabilitySource Source, IReadOnlyList<SecurityFinding> Findings);

    private enum Paging { Link, PageNumber, Single }

    /// <summary>
    /// Lê até <see cref="MaxPages"/> páginas. GitHub pagina por cursor (cabeçalho Link; o parâmetro <c>page</c> é recusado com 400 no Dependabot),
    /// GitLab por número de página e o Azure DevOps devolve tudo de uma vez. 403/404 significam recurso desativado ou sem permissão
    /// e não derrubam as outras fontes.
    /// </summary>
    private static async Task<Read> ReadAsync(VulnerabilityKind kind, string url, AuthenticationHeaderValue auth, CancellationToken ct, string unavailable,
        Func<JsonElement, SecurityFinding> map, Paging paging = Paging.Link, string? arrayProperty = null)
    {
        var findings = new List<SecurityFinding>();
        var truncated = false;
        string? next = paging == Paging.Single ? url : $"{url}{(url.Contains('?') ? '&' : '?')}per_page={PageSize}";
        for (var page = 1; next is not null && page <= MaxPages; page++)
        {
            var current = paging == Paging.PageNumber ? $"{next}&page={page}" : next;
            var (status, body, error, link) = await GetAsync(current, auth, ct);
            if (status is HttpStatusCode.Forbidden or HttpStatusCode.NotFound or HttpStatusCode.Unauthorized or HttpStatusCode.NonAuthoritativeInformation or HttpStatusCode.PaymentRequired)
                return new(new(kind, VulnerabilitySourceStatus.Unavailable, error is null ? unavailable : $"{unavailable} Resposta do serviço ({(int)status}): {error}", SeverityCounts.Empty, false), []);
            if (status != HttpStatusCode.OK || body is null)
                return new(new(kind, VulnerabilitySourceStatus.Error, error is null ? $"O serviço respondeu {(int)status}." : $"O serviço respondeu {(int)status}: {error}", SeverityCounts.Empty, false), []);

            var items = arrayProperty is null ? body : body.Value.ValueKind == JsonValueKind.Object && body.Value.TryGetProperty(arrayProperty, out var inner) ? inner : (JsonElement?)null;
            if (items is not { ValueKind: JsonValueKind.Array }) break;
            var count = 0;
            foreach (var item in items.Value.EnumerateArray()) { findings.Add(map(item)); count++; }

            var hasMore = paging switch { Paging.Link => link is not null, Paging.PageNumber => count >= PageSize, _ => count >= PageSize };
            if (paging == Paging.Single) { truncated = hasMore; break; }
            if (!hasMore) break;
            if (page == MaxPages) truncated = true;
            if (paging == Paging.Link) next = link;
        }
        return new(new(kind, VulnerabilitySourceStatus.Ok, null, SeverityCounts.Of(findings), truncated), findings);
    }

    private static ScmSecurityScan Combine(IEnumerable<Read> reads)
    {
        var list = reads.ToList();
        // fontes "Geral" (GitLab/Azure) são divididas por tipo para os gráficos
        var sources = new List<VulnerabilitySource>();
        foreach (var r in list)
        {
            if (r.Source.Kind != VulnerabilityKind.General || r.Source.Status != VulnerabilitySourceStatus.Ok || r.Findings.Count == 0) { sources.Add(r.Source); continue; }
            sources.AddRange(r.Findings.GroupBy(f => f.Kind).Select(g => new VulnerabilitySource(g.Key, VulnerabilitySourceStatus.Ok, null, SeverityCounts.Of(g), r.Source.Truncated)));
        }
        return new(sources, list.SelectMany(r => r.Findings).ToList());
    }

    private static async Task<(HttpStatusCode Status, JsonElement? Body, string? Error, string? Next)> GetAsync(string url, AuthenticationHeaderValue auth, CancellationToken ct)
    {
        try
        {
            using var cts = CancellationTokenSource.CreateLinkedTokenSource(ct);
            cts.CancelAfter(TimeSpan.FromSeconds(15));
            using var request = new HttpRequestMessage(HttpMethod.Get, url);
            request.Headers.Authorization = auth;
            request.Headers.UserAgent.ParseAdd("Kronyx");
            request.Headers.Accept.ParseAdd("application/json");
            using var response = await Http.SendAsync(request, cts.Token);
            if (response.StatusCode == HttpStatusCode.OK)
            {
                using var doc = JsonDocument.Parse(await response.Content.ReadAsStringAsync(cts.Token));
                return (response.StatusCode, doc.RootElement.Clone(), null, NextLink(response));
            }
            return (response.StatusCode, null, await ErrorMessageAsync(response, cts.Token), null);
        }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested) { throw new ScmActivityException("Tempo esgotado (15 s) ao consultar o serviço."); }
        catch (HttpRequestException e) { throw new ScmActivityException($"Não foi possível conectar: {e.Message}"); }
        catch (JsonException) { throw new ScmActivityException("Resposta inesperada do serviço."); }
    }

    /// <summary>Endereço da próxima página no cabeçalho <c>Link: &lt;url&gt;; rel="next"</c> (paginação por cursor do GitHub).</summary>
    private static string? NextLink(HttpResponseMessage response)
    {
        if (!response.Headers.TryGetValues("Link", out var values)) return null;
        foreach (var part in string.Join(",", values).Split(','))
        {
            if (!part.Contains("rel=\"next\"", StringComparison.OrdinalIgnoreCase)) continue;
            var open = part.IndexOf('<');
            var close = part.IndexOf('>');
            if (open >= 0 && close > open) return part[(open + 1)..close];
        }
        return null;
    }

    /// <summary>Texto "message" que as APIs devolvem junto de um erro (ex.: "Dependabot alerts are disabled for this repository.").</summary>
    private static async Task<string?> ErrorMessageAsync(HttpResponseMessage response, CancellationToken ct)
    {
        try
        {
            using var doc = JsonDocument.Parse(await response.Content.ReadAsStringAsync(ct));
            var message = Str(doc.RootElement, "message") ?? Str(doc.RootElement, "error_description") ?? Str(doc.RootElement, "error");
            return message is { Length: > 0 } ? (message.Length > 200 ? message[..200] + "…" : message) : null;
        }
        catch (JsonException) { return null; }
    }

    private static VulnerabilitySeverity Severity(string? s) => s?.ToLowerInvariant() switch
    {
        "critical" => VulnerabilitySeverity.Critical,
        "high" => VulnerabilitySeverity.High,
        "medium" or "moderate" => VulnerabilitySeverity.Medium,
        _ => VulnerabilitySeverity.Low, // low, info, note, unknown
    };

    /// <summary>Code scanning: usa o nível de segurança quando existe; senão error/warning/note.</summary>
    private static VulnerabilitySeverity CodeSeverity(string? s) => s?.ToLowerInvariant() switch
    {
        "error" => VulnerabilitySeverity.High,
        "warning" => VulnerabilitySeverity.Medium,
        "note" => VulnerabilitySeverity.Low,
        _ => Severity(s),
    };
}
