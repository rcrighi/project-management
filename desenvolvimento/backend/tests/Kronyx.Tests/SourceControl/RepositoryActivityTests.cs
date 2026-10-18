using System.Net;
using System.Net.Sockets;
using System.Text;
using Kronyx.Application.SourceControl;
using Kronyx.Domain.SourceControl;
using Kronyx.Infrastructure.SourceControl;

namespace Kronyx.Tests.SourceControl;

public class RepoLocationTests
{
    [Theory]
    [InlineData("https://github.com/acme/api.git", "github.com", "acme/api")]
    [InlineData("git@github.com:acme/api.git", "github.com", "acme/api")]
    [InlineData("ssh://git@gitlab.acme.com/grupo/sub/api", "gitlab.acme.com", "grupo/sub/api")]
    [InlineData("https://GitHub.com/acme/api/", "github.com", "acme/api")]
    public void Parse_UnderstandsTheCommonFormats(string url, string host, string path)
    {
        var l = RepoLocation.Parse(url);
        Assert.Equal(host, l!.Host);
        Assert.Equal(path, l.Path);
    }

    [Theory]
    [InlineData("")]
    [InlineData("não é url")]
    [InlineData("https://github.com")]
    public void Parse_RejectsInvalid(string url) => Assert.Null(RepoLocation.Parse(url));
}

public class ScmApiRootsTests
{
    [Theory]
    [InlineData(null, "https://api.github.com")]
    [InlineData("", "https://api.github.com")]
    [InlineData("https://github.com", "https://api.github.com")]
    [InlineData("https://github.com/", "https://api.github.com")]
    [InlineData("https://api.github.com", "https://api.github.com")]
    [InlineData("https://ghe.acme.com", "https://ghe.acme.com/api/v3")]
    [InlineData("https://ghe.acme.com/api/v3", "https://ghe.acme.com/api/v3")]
    public void GitHub_PublicAddressesBehaveLikeBlank_OnlyEnterpriseUsesItsOwnApi(string? baseUrl, string expected)
        => Assert.Equal(expected, ScmApiRoots.GitHub(baseUrl));

    [Theory]
    [InlineData(null, "https://api.bitbucket.org/2.0")]
    [InlineData("https://bitbucket.org", "https://api.bitbucket.org/2.0")]
    [InlineData("https://api.bitbucket.org/2.0", "https://api.bitbucket.org/2.0")]
    public void Bitbucket_PublicAddresses(string? baseUrl, string expected) => Assert.Equal(expected, ScmApiRoots.Bitbucket(baseUrl));

    [Theory]
    [InlineData(null, "https://gitlab.com/api/v4")]
    [InlineData("https://gitlab.com", "https://gitlab.com/api/v4")]
    [InlineData("https://gitlab.acme.com/api/v4", "https://gitlab.acme.com/api/v4")]
    public void GitLab_Addresses(string? baseUrl, string expected) => Assert.Equal(expected, ScmApiRoots.GitLab(baseUrl));

    [Fact]
    public void AzureAndGitea() 
    {
        Assert.Equal("https://dev.azure.com", ScmApiRoots.AzureDevOps(null));
        Assert.Equal("https://git.acme.com/api/v1", ScmApiRoots.Gitea("https://git.acme.com/"));
    }
}

public class ScmHostsTests
{
    private static ScmConnection Conn(ScmProvider p, string? baseUrl = null, string? org = null)
        => ScmConnection.Create(new("c", p, baseUrl, p == ScmProvider.Bitbucket ? "u" : null, p == ScmProvider.AzureDevOps ? org ?? "acme" : org, "tok", true), s => s);

    [Fact]
    public void Serves_UsesDefaultHost_OrTheConfiguredServer()
    {
        var repo = RepoLocation.Parse("https://github.com/acme/api")!;
        Assert.True(ScmHosts.Serves(Conn(ScmProvider.GitHub), repo));
        Assert.True(ScmHosts.Serves(Conn(ScmProvider.GitHub, "https://github.com"), repo)); // endereço público informado explicitamente
        Assert.False(ScmHosts.Serves(Conn(ScmProvider.GitLab), repo));
        Assert.False(ScmHosts.Serves(Conn(ScmProvider.GitHub, "https://ghe.acme.com"), repo));
        Assert.True(ScmHosts.Serves(Conn(ScmProvider.Gitea, "https://git.acme.com"), RepoLocation.Parse("git@git.acme.com:acme/x.git")!));
        Assert.True(ScmHosts.Serves(Conn(ScmProvider.AzureDevOps), RepoLocation.Parse("git@ssh.dev.azure.com:v3/acme/proj/repo")!));
        Assert.True(ScmHosts.Serves(Conn(ScmProvider.AzureDevOps), RepoLocation.Parse("https://acme.visualstudio.com/proj/_git/repo")!));
        // a porta identifica servidores próprios em http(s)
        var local = Conn(ScmProvider.Gitea, "http://localhost:3000");
        Assert.True(ScmHosts.Serves(local, RepoLocation.Parse("http://localhost:3000/a/b")!));
        Assert.False(ScmHosts.Serves(local, RepoLocation.Parse("http://localhost:4000/a/b")!));
        Assert.False(ScmHosts.Serves(local, RepoLocation.Parse("http://localhost/a/b")!));
        Assert.True(ScmHosts.Serves(local, RepoLocation.Parse("git@localhost:a/b.git")!));
    }
}

/// <summary>Sobe um servidor HTTP local que imita a API de cada serviço.</summary>
public sealed class FakeScmServer : IDisposable
{
    private readonly HttpListener _listener = new();
    private readonly CancellationTokenSource _stop = new();
    public string Url { get; }
    public List<string> Requests { get; } = [];
    public Func<string, (int Status, string Body)> Handler { get; set; } = _ => (404, "{}");
    /// <summary>Valor do cabeçalho <c>Link</c> a devolver para a requisição (paginação por cursor).</summary>
    public Func<string, string?> Link { get; set; } = _ => null;

    public FakeScmServer()
    {
        Url = StartOnFreePort(_listener);
        _ = Task.Run(async () =>
        {
            while (!_stop.IsCancellationRequested)
            {
                try
                {
                    var ctx = await _listener.GetContextAsync();
                    var raw = ctx.Request.RawUrl!;
                    lock (Requests) Requests.Add(raw);
                    var (status, body) = Handler(raw);
                    var bytes = Encoding.UTF8.GetBytes(body);
                    ctx.Response.StatusCode = status;
                    ctx.Response.ContentType = "application/json";
                    if (Link(raw) is { } link) ctx.Response.AddHeader("Link", link);
                    await ctx.Response.OutputStream.WriteAsync(bytes);
                    ctx.Response.Close();
                }
                catch { break; }
            }
        });
    }

    public void Dispose() { _stop.Cancel(); _listener.Close(); }

    /// <summary>
    /// Pede uma porta livre ao sistema e sobe o listener nela. Como outro teste (rodando em paralelo) ou processo pode
    /// ocupar a porta entre a escolha e o uso, tenta de novo em vez de falhar.
    /// </summary>
    private static string StartOnFreePort(HttpListener listener)
    {
        for (var attempt = 1; ; attempt++)
        {
            var probe = new TcpListener(IPAddress.Loopback, 0);
            probe.Start();
            var port = ((IPEndPoint)probe.LocalEndpoint).Port;
            probe.Stop();

            var url = $"http://127.0.0.1:{port}";
            listener.Prefixes.Clear();
            listener.Prefixes.Add(url + "/");
            try
            {
                listener.Start();
                return url;
            }
            catch (HttpListenerException) when (attempt < 10) { }
        }
    }
}

public class HttpScmActivityClientTests
{
    private readonly HttpScmActivityClient _client = new();

    private static ScmConnectionAccess Access(ScmProvider p, string url, string? user = null, string? org = null) => new(p, url, user, org, "tok");

    [Fact]
    public async Task GitHub_UsesTheLatestPushEvent()
    {
        using var server = new FakeScmServer();
        server.Handler = url => url.StartsWith("/api/v3/repos/acme/api/events")
            ? (200, """[{"type":"WatchEvent"},{"type":"PushEvent","created_at":"2026-10-17T14:30:00Z","actor":{"login":"ana","display_login":"ana"},"payload":{"ref":"refs/heads/feature/x","head":"abcdef1234567","commits":[{"message":"primeiro"},{"message":"corrige login\n\ndetalhe"}]}}]""")
            : (404, "{}");
        var push = await _client.GetLastPushAsync(Access(ScmProvider.GitHub, server.Url), RepoLocation.Parse("https://github.acme.com/acme/api")!, null);
        Assert.Equal("ana", push!.Author);
        Assert.Equal("feature/x", push.Branch);
        Assert.Equal(new DateTime(2026, 10, 17, 14, 30, 0, DateTimeKind.Utc), push.At);
        Assert.Equal("corrige login", push.Message);
        Assert.Equal("abcdef1", push.Sha);
    }

    [Fact]
    public async Task GitHub_WithConfiguredBranch_UsesItsLatestCommit()
    {
        using var server = new FakeScmServer();
        server.Handler = url => url.Contains("/commits?sha=release")
            ? (200, """[{"sha":"1234567890","author":{"login":"bruno"},"commit":{"message":"ajuste","committer":{"date":"2026-10-10T08:00:00Z"},"author":{"name":"Bruno S."}}}]""")
            : (404, "{}");
        var push = await _client.GetLastPushAsync(Access(ScmProvider.GitHub, server.Url), RepoLocation.Parse("https://x/acme/api")!, "release");
        Assert.Equal(("bruno", "release"), (push!.Author, push.Branch));
    }

    [Fact]
    public async Task GitHub_EmptyRepository_ReturnsNull()
    {
        using var server = new FakeScmServer();
        server.Handler = url => url.Contains("/events") ? (200, "[]") : url.Contains("/commits") ? (409, "{}") : (200, """{"default_branch":"main"}""");
        Assert.Null(await _client.GetLastPushAsync(Access(ScmProvider.GitHub, server.Url), RepoLocation.Parse("https://x/acme/api")!, null));
    }

    [Fact]
    public async Task GitLab_PushEvent_AndBranchFallback()
    {
        using var server = new FakeScmServer();
        server.Handler = url =>
            url.Contains("/events") ? (200, """[{"created_at":"2026-10-16T09:00:00.000Z","author":{"username":"carla"},"push_data":{"ref":"develop","commit_title":"nova rota","commit_to":"9999999aaaa"}}]""") : (404, "{}");
        var push = await _client.GetLastPushAsync(Access(ScmProvider.GitLab, server.Url), RepoLocation.Parse("https://gitlab.acme.com/grupo/sub/api")!, null);
        Assert.Equal(("carla", "develop"), (push!.Author, push.Branch));
        Assert.Contains(server.Requests, r => r.StartsWith("/api/v4/projects/grupo%2Fsub%2Fapi/events"));

        server.Handler = url => url.Contains("/events") ? (200, "[]")
            : (200, """[{"name":"old","commit":{"committed_date":"2026-01-01T00:00:00Z","author_name":"X"}},{"name":"hotfix","commit":{"committed_date":"2026-10-01T00:00:00Z","author_name":"Dora","title":"fix","id":"abcdefghij"}}]""");
        var fallback = await _client.GetLastPushAsync(Access(ScmProvider.GitLab, server.Url), RepoLocation.Parse("https://gitlab.acme.com/grupo/sub/api")!, null);
        Assert.Equal(("Dora", "hotfix"), (fallback!.Author, fallback.Branch));
    }

    [Fact]
    public async Task Bitbucket_UsesTheMostRecentlyUpdatedBranch()
    {
        using var server = new FakeScmServer();
        server.Handler = url => url.Contains("/refs/branches")
            ? (200, """{"values":[{"name":"main","target":{"date":"2026-10-15T10:00:00+00:00","hash":"aaaaaaaaaa","message":"merge","author":{"raw":"Eva <e@x>","user":{"display_name":"Eva Lima"}}}}]}""") : (404, "{}");
        var push = await _client.GetLastPushAsync(Access(ScmProvider.Bitbucket, server.Url, "eva"), RepoLocation.Parse("https://bitbucket.org/acme/api")!, null);
        Assert.Equal(("Eva Lima", "main"), (push!.Author, push.Branch));
        Assert.Contains(server.Requests, r => r.StartsWith("/2.0/repositories/acme/api/refs/branches"));
    }

    [Fact]
    public async Task AzureDevOps_ReadsPusherAndBranchFromThePushList()
    {
        using var server = new FakeScmServer();
        server.Handler = url => url.StartsWith("/acme/proj/_apis/git/repositories/repo/pushes")
            ? (200, """{"value":[{"date":"2026-10-14T18:00:00Z","pushedBy":{"displayName":"Fábio"},"refUpdates":[{"name":"refs/heads/main","newObjectId":"0123456789"}]}]}""") : (404, "{}");
        var push = await _client.GetLastPushAsync(Access(ScmProvider.AzureDevOps, server.Url, org: "acme"), RepoLocation.Parse("https://dev.azure.com/acme/proj/_git/repo")!, null);
        Assert.Equal(("Fábio", "main", "0123456"), (push!.Author, push.Branch, push.Sha));
    }

    [Fact]
    public async Task Gitea_PicksTheNewestBranch()
    {
        using var server = new FakeScmServer();
        server.Handler = url => url.Contains("/branches")
            ? (200, """[{"name":"a","commit":{"timestamp":"2026-01-01T00:00:00Z","author":{"username":"x"}}},{"name":"b","commit":{"timestamp":"2026-10-12T00:00:00Z","message":"msg","id":"fedcba9876","author":{"username":"gil"}}}]""") : (404, "{}");
        var push = await _client.GetLastPushAsync(Access(ScmProvider.Gitea, server.Url), RepoLocation.Parse($"{server.Url}/acme/api")!, null);
        Assert.Equal(("gil", "b"), (push!.Author, push.Branch));
    }

    [Theory]
    [InlineData(401, "Token recusado")]
    [InlineData(404, "não encontrado")]
    [InlineData(500, "500")]
    public async Task HttpErrors_BecomeFriendlyMessages(int status, string expected)
    {
        using var server = new FakeScmServer();
        server.Handler = _ => (status, "{}");
        var e = await Assert.ThrowsAsync<ScmActivityException>(() => _client.GetLastPushAsync(Access(ScmProvider.GitLab, server.Url), RepoLocation.Parse("https://x/acme/api")!, null));
        Assert.Contains(expected, e.Message);
    }
}
