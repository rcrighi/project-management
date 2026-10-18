using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using Kronyx.Application.SourceControl;
using Kronyx.Domain.SourceControl;

namespace Kronyx.Tests.Api;

public class ScmConnectionsApiTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private static readonly JsonSerializerOptions J = new(JsonSerializerDefaults.Web) { Converters = { new JsonStringEnumConverter() } };
    private readonly HttpClient _client = factory.CreateAuthenticatedClient();
    private const string Url = "/api/settings/repositories/connections";

    private Task<HttpResponseMessage> Post(ScmConnectionRequest r) => _client.PostAsJsonAsync(Url, r, J);

    [Fact]
    public async Task RequiresToken()
        => Assert.Equal(HttpStatusCode.Unauthorized, (await factory.CreateClient().GetAsync(Url)).StatusCode);

    [Fact]
    public async Task Create_NeverReturnsToken_AndKeepsItOnUpdateWithBlankToken()
    {
        var created = await (await Post(new("GitHub da empresa", ScmProvider.GitHub, null, null, "acme", "ghp_secret1234567890wxyz", true))).Content.ReadFromJsonAsync<ScmConnectionResponse>(J);
        Assert.True(created!.HasToken);
        Assert.Equal("…wxyz", created.TokenHint);
        Assert.DoesNotContain("ghp_secret", await (await _client.GetAsync(Url)).Content.ReadAsStringAsync());

        var updated = await _client.PutAsJsonAsync($"{Url}/{created.Id}", new ScmConnectionRequest("GitHub renomeado", ScmProvider.GitHub, null, null, "acme", "", false), J);
        Assert.True(updated.IsSuccessStatusCode);
        var again = await updated.Content.ReadFromJsonAsync<ScmConnectionResponse>(J);
        Assert.True(again!.HasToken);
        Assert.Equal("…wxyz", again.TokenHint);
        Assert.Equal("GitHub renomeado", again.Name);
        Assert.False(again.Active);
    }

    [Fact]
    public async Task Validates_RequiredFieldsPerProvider()
    {
        Assert.Equal(HttpStatusCode.BadRequest, (await Post(new("Sem token", ScmProvider.GitLab, null, null, null, null, true))).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await Post(new("", ScmProvider.GitLab, null, null, null, "glpat-abcd", true))).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await Post(new("Gitea sem endereço", ScmProvider.Gitea, null, null, null, "tok-abcd", true))).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await Post(new("Endereço inválido", ScmProvider.GitLab, "ftp://x", null, null, "glpat-abcd", true))).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await Post(new("Bitbucket sem usuário", ScmProvider.Bitbucket, null, null, null, "app-pass", true))).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await Post(new("Azure sem organização", ScmProvider.AzureDevOps, null, null, null, "pat-abcd", true))).StatusCode);

        var gitea = await Post(new("Gitea interno", ScmProvider.Gitea, "https://git.acme.com/", null, null, "tok-abcd", true));
        Assert.Equal(HttpStatusCode.Created, gitea.StatusCode);
        Assert.Equal("https://git.acme.com", (await gitea.Content.ReadFromJsonAsync<ScmConnectionResponse>(J))!.BaseUrl);
    }

    [Fact]
    public async Task ChangingProvider_RequiresANewToken()
    {
        var c = await (await Post(new("Trocar", ScmProvider.GitHub, null, null, null, "ghp_token0001", true))).Content.ReadFromJsonAsync<ScmConnectionResponse>(J);
        var bad = await _client.PutAsJsonAsync($"{Url}/{c!.Id}", new ScmConnectionRequest("Trocar", ScmProvider.GitLab, null, null, null, "", true), J);
        Assert.Equal(HttpStatusCode.BadRequest, bad.StatusCode);
    }

    [Fact]
    public async Task Test_ReportsFailureForUnreachableServer_AndDelete_Works()
    {
        var c = await (await Post(new("Fora do ar", ScmProvider.Gitea, "http://127.0.0.1:1", null, null, "tok-abcd", true))).Content.ReadFromJsonAsync<ScmConnectionResponse>(J);
        var result = await (await _client.PostAsync($"{Url}/{c!.Id}/test", null)).Content.ReadFromJsonAsync<ScmTestResult>(J);
        Assert.False(result!.Ok);
        Assert.Equal(HttpStatusCode.NoContent, (await _client.DeleteAsync($"{Url}/{c.Id}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await _client.DeleteAsync($"{Url}/{c.Id}")).StatusCode);
    }
}
