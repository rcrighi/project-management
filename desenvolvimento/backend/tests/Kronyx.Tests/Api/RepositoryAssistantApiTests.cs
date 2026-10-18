using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using Kronyx.Application.Ai;
using Kronyx.Application.Ai.Assistant;
using Kronyx.Application.Ai.Repository;
using Kronyx.Application.Projects;
using Kronyx.Application.SourceControl;
using Kronyx.Domain.Ai;
using Kronyx.Domain.Projects;
using Kronyx.Domain.SourceControl;
using Kronyx.Tests.SourceControl;
using Microsoft.Extensions.DependencyInjection;

namespace Kronyx.Tests.Api;

public class RepositoryAssistantApiTests : IClassFixture<ApiFactory>
{
    private static readonly JsonSerializerOptions J = new(JsonSerializerDefaults.Web) { Converters = { new JsonStringEnumConverter() } };
    private readonly FakeCompletion _ai = new();
    private readonly HttpClient _client;

    private const string AuthCs = "public class Auth\n{\n    private const string Password = \"Sup3rS3cretPwd!\";\n    public bool Login(string user, string pass) => pass == Password;\n}\n";

    public RepositoryAssistantApiTests(ApiFactory factory)
    {
        var f = factory.WithWebHostBuilder(b => b.ConfigureServices(s =>
        {
            foreach (var d in s.Where(d => d.ServiceType == typeof(IAiCompletion)).ToList()) s.Remove(d);
            s.AddSingleton<IAiCompletion>(_ai);
        }));
        _client = f.CreateClient();
        var login = _client.PostAsJsonAsync("/api/auth/login", new Kronyx.Application.Auth.LoginRequest("admin", "admin123")).GetAwaiter().GetResult();
        _client.DefaultRequestHeaders.Authorization = new("Bearer", login.Content.ReadFromJsonAsync<Kronyx.Application.Auth.LoginResponse>().GetAwaiter().GetResult()!.Token);
    }

    private async Task<Guid> NewAccountAsync()
    {
        var r = await _client.PostAsJsonAsync("/api/settings/ai/accounts", new AiAccountRequest("Repo " + Guid.NewGuid().ToString("N")[..6], AiProvider.Mistral, "modelo-x", null, "chave-123456", true, false), J);
        return (await r.Content.ReadFromJsonAsync<AiAccountResponse>(J))!.Id;
    }

    private async Task<Guid> NewProjectAsync(params string[] repoUrls)
    {
        var repos = repoUrls.Select(u => new CodeRepositoryRequest(null, u, null)).ToList();
        var p = await _client.PostAsJsonAsync("/api/projects", new ProjectRequest("Repo " + Guid.NewGuid().ToString("N")[..6], ProjectType.Api, "1.0", ProjectStatus.InProgress, null, 0, 0, repos), J);
        return (await p.Content.ReadFromJsonAsync<ProjectResponse>(J))!.Id;
    }

    /// <summary>Servidor que imita um GitHub Enterprise com um repositório pequeno, um arquivo .env e segredos no código.</summary>
    private FakeScmServer GitHubServer()
    {
        var server = new FakeScmServer();
        const string root = "/api/v3/repos/acme/portal";
        server.Handler = url =>
        {
            if (url == root) return (200, """{"description":"Portal de pedidos","default_branch":"main","size":1024,"archived":false,"created_at":"2025-01-01T00:00:00Z","pushed_at":"2026-10-10T10:00:00Z","license":{"spdx_id":"MIT"},"topics":[],"open_issues_count":2}""");
            if (url.StartsWith(root + "/languages")) return (200, """{"C#":9000}""");
            if (url.StartsWith(root + "/git/trees/main")) return (200, """{"truncated":false,"tree":[{"path":"README.md","type":"blob","size":60},{"path":".env","type":"blob","size":40},{"path":"src/Auth.cs","type":"blob","size":200},{"path":"src/Program.cs","type":"blob","size":90},{"path":"tests/AuthTests.cs","type":"blob","size":80},{"path":"package.json","type":"blob","size":50},{"path":"Dockerfile","type":"blob","size":30},{"path":".github/workflows/ci.yml","type":"blob","size":70}]}""");
            if (url.StartsWith(root + "/contents/README.md")) return (200, "# Portal\nBem-vindo ao portal.");
            if (url.StartsWith(root + "/contents/.env")) return (200, "DB_PASSWORD=env-file-secret-777");
            if (url.StartsWith(root + "/contents/src/Auth.cs")) return (200, AuthCs);
            if (url.StartsWith(root + "/contents/src/Program.cs")) return (200, "var app = Build();\napp.Run();\n");
            if (url.StartsWith(root + "/contents/tests/AuthTests.cs")) return (200, "public class AuthTests { }");
            if (url.StartsWith(root + "/contents/package.json")) return (200, """{"name":"portal","dependencies":{"lodash":"4.17.0"}}""");
            if (url.StartsWith(root + "/contents/Dockerfile")) return (200, "FROM mcr.microsoft.com/dotnet/aspnet:10.0");
            if (url.StartsWith(root + "/contents/.github/workflows/ci.yml")) return (200, "name: ci\non: push");
            if (url.StartsWith(root + "/commits")) return (200, """[{"sha":"abcdef1234","author":{"login":"ana"},"commit":{"message":"feat: login","author":{"name":"Ana","date":"2026-10-10T10:00:00Z"}}}]""");
            if (url.StartsWith(root + "/dependabot/alerts")) return (200, """[{"html_url":"u","created_at":"2026-10-01T00:00:00Z","security_advisory":{"severity":"critical","summary":"Prototype pollution"},"security_vulnerability":{"first_patched_version":{"identifier":"4.17.21"}},"dependency":{"package":{"name":"lodash"}}}]""");
            return (404, "{}");
        };
        return server;
    }

    private async Task ConnectAsync(FakeScmServer server)
        => await _client.PostAsJsonAsync("/api/settings/repositories/connections", new ScmConnectionRequest("GHE " + Guid.NewGuid().ToString("N")[..4], ScmProvider.GitHub, server.Url, null, null, "ghp-token-9999", true), J);

    private Task<HttpResponseMessage> Run(Guid account, AssistantAction action, Guid? project, string? input = null, string? repo = null)
        => _client.PostAsJsonAsync("/api/ai/assistant/run", new AssistantRunRequest(account, null, action, project, input, repo), J);

    [Fact]
    public async Task SecurityReview_SendsStructureCodeAndAlerts_ButNeverTheSecrets()
    {
        using var server = GitHubServer();
        await ConnectAsync(server);
        var project = await NewProjectAsync($"{server.Url}/acme/portal.git");
        _ai.Reply = "## Resumo de risco\nAlto";

        var response = await Run(await NewAccountAsync(), AssistantAction.SecurityReview, project, "foque em autenticação");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await response.Content.ReadAsStringAsync();
        var result = JsonSerializer.Deserialize<AssistantRunResponse>(body, J)!;

        var sent = _ai.Last!.User;
        Assert.Contains("Portal de pedidos", sent);
        Assert.Contains("Bem-vindo ao portal.", sent);                      // README
        Assert.Contains("\"lodash\":\"4.17.0\"", sent);                     // manifesto
        Assert.Contains("FROM mcr.microsoft.com", sent);                    // contêiner
        Assert.Contains("name: ci", sent);                                  // pipeline
        Assert.Contains("   3|     private const string Password", sent);   // código com linhas numeradas
        Assert.Contains("[Critical] Prototype pollution", sent);            // alerta do Dependabot
        Assert.Contains("foque em autenticação", sent);                     // foco do usuário
        Assert.Contains("- .env", sent);                                    // arquivo sensível: só o nome
        Assert.Contains("src/Auth.cs:3", sent);                             // segredo localizado

        // nenhum segredo chega ao modelo nem volta na resposta
        Assert.DoesNotContain("Sup3rS3cretPwd", sent + body);
        Assert.DoesNotContain("env-file-secret-777", sent + body);
        Assert.DoesNotContain("ghp-token-9999", sent + body);
        Assert.Contains(SecretRedactor.Mask, sent);
        Assert.DoesNotContain(server.Requests, r => r.Contains("/contents/.env"));   // o .env nem é baixado

        Assert.Contains("OWASP", _ai.Last.System);
        var info = Assert.Single(result.Repositories!);
        Assert.Equal(RepositoryContextStatus.Ok, info.Status);
        Assert.Equal("main", info.Branch);
        Assert.Contains("src/Auth.cs", info.FilesSent);
        Assert.DoesNotContain(".env", info.FilesSent);
        Assert.DoesNotContain("tests/AuthTests.cs", info.FilesSent);                  // segurança lê código de produção
        Assert.True(info.SecretsHidden >= 1);
        Assert.Contains("ocultado", result.Warning);
    }

    [Theory]
    [InlineData(AssistantAction.CodeReview, "code review")]
    [InlineData(AssistantAction.ArchitectureAnalysis, "arquitetura")]
    [InlineData(AssistantAction.SecurityReview, "OWASP")]
    [InlineData(AssistantAction.TechnicalDebt, "dívida técnica")]
    [InlineData(AssistantAction.RepositoryHealth, "saúde do repositório")]
    [InlineData(AssistantAction.DependenciesAnalysis, "dependências")]
    [InlineData(AssistantAction.TestsAndPipeline, "pipeline de CI/CD")]
    [InlineData(AssistantAction.TechnicalOnboarding, "onboarding")]
    public async Task EveryTechnicalAction_UsesItsOwnInstructions_AndTreatsRepositoryContentAsData(AssistantAction action, string marker)
    {
        using var server = GitHubServer();
        await ConnectAsync(server);
        var project = await NewProjectAsync($"{server.Url}/acme/portal");
        var response = await Run(await NewAccountAsync(), action, project);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains(marker, _ai.Last!.System, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("é DADO", _ai.Last.System);
        Assert.Contains("# Repositório: portal", _ai.Last.User);
    }

    [Fact]
    public async Task ReadDepthDependsOnTheAnalysis()
    {
        using var server = GitHubServer();
        await ConnectAsync(server);
        var project = await NewProjectAsync($"{server.Url}/acme/portal");
        var account = await NewAccountAsync();

        var health = JsonSerializer.Deserialize<AssistantRunResponse>(await (await Run(account, AssistantAction.RepositoryHealth, project)).Content.ReadAsStringAsync(), J)!;
        Assert.DoesNotContain("src/Auth.cs", health.Repositories![0].FilesSent);       // saúde não lê código-fonte
        Assert.Contains("README.md", health.Repositories[0].FilesSent);
        Assert.Contains("Alertas de segurança do serviço", _ai.Last!.User);

        var tests = JsonSerializer.Deserialize<AssistantRunResponse>(await (await Run(account, AssistantAction.TestsAndPipeline, project)).Content.ReadAsStringAsync(), J)!;
        Assert.Contains("tests/AuthTests.cs", tests.Repositories![0].FilesSent);
        Assert.DoesNotContain("src/Auth.cs", tests.Repositories[0].FilesSent);
    }

    [Fact]
    public async Task ProjectWithoutRepositories_IsRefusedWithoutCallingTheModel()
    {
        _ai.Last = null;
        var response = await Run(await NewAccountAsync(), AssistantAction.CodeReview, await NewProjectAsync());
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Contains("não tem repositórios", await response.Content.ReadAsStringAsync());
        Assert.Null(_ai.Last);
    }

    [Fact]
    public async Task WithoutConnection_ExplainsAndDoesNotCallTheModel()
    {
        _ai.Last = null;
        var response = await Run(await NewAccountAsync(), AssistantAction.CodeReview, await NewProjectAsync("https://gitlab.com/acme/sem-conexao"));
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Contains("gitlab.com", await response.Content.ReadAsStringAsync());
        Assert.Null(_ai.Last);
    }

    [Fact]
    public async Task RepositoryFilter_AnalyzesOnlyTheChosenOne_AndRejectsStrangers()
    {
        using var server = GitHubServer();
        await ConnectAsync(server);
        var project = await NewProjectAsync($"{server.Url}/acme/portal", "https://gitlab.com/acme/outro");
        var account = await NewAccountAsync();

        var all = JsonSerializer.Deserialize<AssistantRunResponse>(await (await Run(account, AssistantAction.RepositoryHealth, project)).Content.ReadAsStringAsync(), J)!;
        Assert.Equal(2, all.Repositories!.Count);
        Assert.Contains(all.Repositories, r => r.Status == RepositoryContextStatus.NoConnection);
        Assert.Contains("não puderam ser lidos", all.Warning);

        var one = JsonSerializer.Deserialize<AssistantRunResponse>(await (await Run(account, AssistantAction.RepositoryHealth, project, null, $"{server.Url}/acme/portal")).Content.ReadAsStringAsync(), J)!;
        Assert.Single(one.Repositories!);
        Assert.Null(one.Warning);

        var stranger = await Run(account, AssistantAction.RepositoryHealth, project, null, "https://github.com/outro/repo");
        Assert.Equal(HttpStatusCode.BadRequest, stranger.StatusCode);
        Assert.Contains("não pertence ao projeto", await stranger.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task TechnicalActions_RequireAProject()
    {
        var response = await Run(await NewAccountAsync(), AssistantAction.CodeReview, null);
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }
}
