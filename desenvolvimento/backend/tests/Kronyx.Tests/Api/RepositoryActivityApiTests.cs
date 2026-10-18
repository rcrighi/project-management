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

public class RepositoryActivityApiTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private static readonly JsonSerializerOptions J = new(JsonSerializerDefaults.Web) { Converters = { new JsonStringEnumConverter() } };
    private readonly HttpClient _client = factory.CreateAuthenticatedClient();

    private async Task<Guid> ProjectWith(params string[] urls)
    {
        var repos = urls.Select(u => new CodeRepositoryRequest(null, u, null)).ToList();
        var response = await _client.PostAsJsonAsync("/api/projects", new ProjectRequest("Atividade " + Guid.NewGuid(), ProjectType.Api, "1.0", ProjectStatus.InProgress, null, 0, 0, repos), J);
        return (await response.Content.ReadFromJsonAsync<ProjectResponse>(J))!.Id;
    }

    private Task<List<RepositoryActivityResponse>?> Activity(Guid id) => _client.GetFromJsonAsync<List<RepositoryActivityResponse>>($"/api/projects/{id}/repositories/activity", J);

    [Fact]
    public async Task RequiresToken()
        => Assert.Equal(HttpStatusCode.Unauthorized, (await factory.CreateClient().GetAsync($"/api/projects/{Guid.NewGuid()}/repositories/activity")).StatusCode);

    [Fact]
    public async Task UnknownProject_Is404()
        => Assert.Equal(HttpStatusCode.NotFound, (await _client.GetAsync($"/api/projects/{Guid.NewGuid()}/repositories/activity")).StatusCode);

    [Fact]
    public async Task ProjectWithoutRepositories_ReturnsEmptyList()
        => Assert.Empty((await Activity(await ProjectWith()))!);

    [Fact]
    public async Task WithoutMatchingConnection_ExplainsWhatToDo()
    {
        var list = await Activity(await ProjectWith("https://bitbucket.org/acme/sem-conexao"));
        var item = Assert.Single(list!);
        Assert.Equal(RepositoryActivityStatus.NoConnection, item.Status);
        Assert.Contains("Configurações", item.Message);
        Assert.Null(item.LastPush);
    }

    [Fact]
    public async Task WithConnection_ReturnsLastPush_AndNeverTheToken()
    {
        using var server = new FakeScmServer();
        server.Handler = url => url.Contains("/branches")
            ? (200, """[{"name":"release","commit":{"timestamp":"2026-10-12T10:00:00Z","message":"versão 2","id":"abcdef1234","author":{"username":"gil"}}}]""") : (404, "{}");
        var created = await _client.PostAsJsonAsync("/api/settings/repositories/connections", new ScmConnectionRequest("Gitea teste", ScmProvider.Gitea, server.Url, null, null, "gitea-secret-token-1234", true), J);
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);

        var id = await ProjectWith($"{server.Url}/acme/portal.git");
        var raw = await (await _client.GetAsync($"/api/projects/{id}/repositories/activity")).Content.ReadAsStringAsync();
        Assert.DoesNotContain("gitea-secret", raw);

        var item = Assert.Single((await Activity(id))!);
        Assert.Equal(RepositoryActivityStatus.Ok, item.Status);
        Assert.Equal("Gitea teste", item.ConnectionName);
        Assert.Equal(("gil", "release"), (item.LastPush!.Author, item.LastPush.Branch));
        Assert.Equal(new DateTime(2026, 10, 12, 10, 0, 0, DateTimeKind.Utc), item.LastPush.At);
    }

    [Fact]
    public async Task ServiceFailure_IsReportedPerRepository_WithoutFailingTheRequest()
    {
        using var server = new FakeScmServer();
        server.Handler = _ => (401, "{}");
        await _client.PostAsJsonAsync("/api/settings/repositories/connections", new ScmConnectionRequest("Gitea recusado", ScmProvider.Gitea, server.Url, null, null, "ruim-1234", true), J);
        var id = await ProjectWith($"{server.Url}/acme/portal", "https://bitbucket.org/acme/outro");
        var list = await Activity(id);
        Assert.Equal(2, list!.Count);
        Assert.Equal(RepositoryActivityStatus.Error, list[0].Status);
        Assert.Contains("Token recusado", list[0].Message);
        Assert.Equal(RepositoryActivityStatus.NoConnection, list[1].Status);
    }

    [Fact]
    public async Task InactiveConnection_IsIgnored()
    {
        using var server = new FakeScmServer();
        await _client.PostAsJsonAsync("/api/settings/repositories/connections", new ScmConnectionRequest("Gitea inativa", ScmProvider.Gitea, server.Url, null, null, "tok-1234", false), J);
        var item = Assert.Single((await Activity(await ProjectWith($"{server.Url}/acme/portal")))!);
        Assert.Equal(RepositoryActivityStatus.NoConnection, item.Status);
    }
}
