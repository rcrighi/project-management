using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using Kronyx.Application.Projects;
using Kronyx.Application.SourceControl;
using Kronyx.Domain.Projects;
using Kronyx.Domain.SourceControl;
using Kronyx.Tests.SourceControl;

namespace Kronyx.Tests.Api;

public class RepositoryVulnerabilitiesApiTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private static readonly JsonSerializerOptions J = new(JsonSerializerDefaults.Web) { Converters = { new JsonStringEnumConverter() } };
    private readonly HttpClient _client = factory.CreateAuthenticatedClient();

    private const string Item = """{"html_url":"https://x/IDX","created_at":"2026-10-0DAYT00:00:00Z","security_advisory":{"severity":"SEV","summary":"vuln IDX"},"dependency":{"package":{"name":"pkgIDX"}}}""";

    private async Task<Guid> ProjectWith(params string[] urls)
    {
        var repos = urls.Select(u => new CodeRepositoryRequest(null, u, null)).ToList();
        var response = await _client.PostAsJsonAsync("/api/projects", new ProjectRequest("Vuln " + Guid.NewGuid(), ProjectType.Api, "1.0", ProjectStatus.InProgress, null, 0, 0, repos), J);
        return (await response.Content.ReadFromJsonAsync<ProjectResponse>(J))!.Id;
    }

    private Task<List<RepositoryVulnerabilityResponse>?> Get(Guid id) => _client.GetFromJsonAsync<List<RepositoryVulnerabilityResponse>>($"/api/projects/{id}/repositories/vulnerabilities", J);

    [Fact]
    public async Task RequiresToken()
        => Assert.Equal(HttpStatusCode.Unauthorized, (await factory.CreateClient().GetAsync($"/api/projects/{Guid.NewGuid()}/repositories/vulnerabilities")).StatusCode);

    [Fact]
    public async Task UnknownProject_Is404()
        => Assert.Equal(HttpStatusCode.NotFound, (await _client.GetAsync($"/api/projects/{Guid.NewGuid()}/repositories/vulnerabilities")).StatusCode);

    [Fact]
    public async Task ProjectWithoutRepositories_ReturnsEmptyList() => Assert.Empty((await Get(await ProjectWith()))!);

    [Fact]
    public async Task WithoutConnection_ExplainsWhatToDo()
    {
        var item = Assert.Single((await Get(await ProjectWith("https://gitlab.com/acme/sem-conexao")))!);
        Assert.Equal(RepositoryVulnerabilityStatus.NoConnection, item.Status);
        Assert.Equal(0, item.Counts.Total);
    }

    [Fact]
    public async Task UnsupportedService_IsReportedAsSuch()
    {
        using var server = new FakeScmServer();
        await _client.PostAsJsonAsync("/api/settings/repositories/connections", new ScmConnectionRequest("Gitea", ScmProvider.Gitea, server.Url, null, null, "tok-1234", true), J);
        var item = Assert.Single((await Get(await ProjectWith($"{server.Url}/acme/x")))!);
        Assert.Equal(RepositoryVulnerabilityStatus.Unsupported, item.Status);
    }

    [Fact]
    public async Task WithGitHubConnection_ReturnsCountsSourcesAndMostSevereFindingsFirst()
    {
        using var server = new FakeScmServer();
        server.Handler = url => url.Contains("/dependabot/alerts")
            ? (200, "[" + string.Join(",", new[] { "low", "critical", "medium", "high", "high", "low", "medium" }.Select((sev, i) =>
                Item.Replace("SEV", sev).Replace("IDX", i.ToString()).Replace("DAY", (i + 1).ToString()))) + "]")
            : (404, "{}");
        await _client.PostAsJsonAsync("/api/settings/repositories/connections", new ScmConnectionRequest("GHE", ScmProvider.GitHub, server.Url, null, null, "ghp-secret-9999", true), J);
        var id = await ProjectWith($"{server.Url}/acme/portal.git");

        var raw = await (await _client.GetAsync($"/api/projects/{id}/repositories/vulnerabilities")).Content.ReadAsStringAsync();
        Assert.DoesNotContain("ghp-secret", raw);

        var item = Assert.Single((await Get(id))!);
        Assert.Equal(RepositoryVulnerabilityStatus.Ok, item.Status);
        Assert.Equal(new SeverityCounts(1, 2, 2, 2), item.Counts);
        Assert.Equal(VulnerabilitySourceStatus.Ok, item.Sources.Single(s => s.Kind == VulnerabilityKind.Dependencies).Status);
        Assert.Equal(VulnerabilitySourceStatus.Unavailable, item.Sources.Single(s => s.Kind == VulnerabilityKind.Code).Status);
        Assert.Equal(5, item.TopFindings.Count);
        Assert.Equal(VulnerabilitySeverity.Critical, item.TopFindings[0].Severity);
        Assert.True(item.TopFindings.Zip(item.TopFindings.Skip(1)).All(p => p.First.Severity <= p.Second.Severity));
    }

    [Fact]
    public async Task EverythingUnavailable_IsReportedAsUnavailable()
    {
        using var server = new FakeScmServer();
        server.Handler = _ => (403, "{}");
        await _client.PostAsJsonAsync("/api/settings/repositories/connections", new ScmConnectionRequest("GHE sem permissão", ScmProvider.GitHub, server.Url, null, null, "ghp-1234", true), J);
        var item = Assert.Single((await Get(await ProjectWith($"{server.Url}/acme/portal")))!);
        Assert.Equal(RepositoryVulnerabilityStatus.Unavailable, item.Status);
        Assert.Contains("Dependabot", item.Message);
    }
}
