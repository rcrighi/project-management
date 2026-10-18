using Kronyx.Application.Ai.Repository;
using Kronyx.Application.SourceControl;
using Kronyx.Domain.SourceControl;
using Kronyx.Infrastructure.SourceControl;

namespace Kronyx.Tests.SourceControl;

public class HttpScmContentClientTests
{
    private readonly HttpScmContentClient _client = new();
    private static ScmConnectionAccess Access(ScmProvider p, string url, string? user = null) => new(p, url, user, null, "tok");

    [Fact]
    public async Task GitHub_ReadsOverviewTreeFileAndCommits()
    {
        using var server = new FakeScmServer();
        server.Handler = url =>
            url.StartsWith("/api/v3/repos/acme/portal/languages") ? (200, """{"C#":8000,"TypeScript":2000}""")
            : url.StartsWith("/api/v3/repos/acme/portal/git/trees/main") ? (200, """{"truncated":false,"tree":[{"path":"README.md","type":"blob","size":120},{"path":"src","type":"tree"},{"path":"src/App.cs","type":"blob","size":900}]}""")
            : url.StartsWith("/api/v3/repos/acme/portal/contents/src/App.cs") ? (200, "class App { }")
            : url.StartsWith("/api/v3/repos/acme/portal/commits") ? (200, """[{"sha":"abc1234567","author":{"login":"ana"},"commit":{"message":"feat: x\n\ncorpo","author":{"name":"Ana","date":"2026-10-10T10:00:00Z"}}}]""")
            : url == "/api/v3/repos/acme/portal" ? (200, """{"description":"Portal","default_branch":"main","size":2048,"archived":false,"created_at":"2025-01-01T00:00:00Z","pushed_at":"2026-10-10T10:00:00Z","license":{"spdx_id":"MIT"},"topics":["web"],"open_issues_count":4}""")
            : (404, "{}");
        var access = Access(ScmProvider.GitHub, server.Url);
        var repo = RepoLocation.Parse("https://ghe.acme.com/acme/portal.git")!;

        var overview = await _client.GetOverviewAsync(access, repo);
        Assert.Equal(("Portal", "main", "MIT", 4), (overview.Description, overview.DefaultBranch, overview.License, overview.OpenIssues));
        Assert.Equal(8000, overview.Languages["C#"]);
        Assert.Equal(["web"], overview.Topics);

        var tree = await _client.GetTreeAsync(access, repo, "main");
        Assert.Equal(["README.md", "src/App.cs"], tree.Files.Select(f => f.Path)); // pastas ficam de fora
        Assert.Equal(900, tree.Files[1].Size);

        Assert.Equal("class App { }", await _client.GetFileAsync(access, repo, "main", "src/App.cs", 1000));
        Assert.Null(await _client.GetFileAsync(access, repo, "main", "src/Missing.cs", 1000));

        var commits = await _client.GetCommitsAsync(access, repo, "main", 10);
        Assert.Equal(("ana", "abc1234567"), (commits[0].Author, commits[0].Sha));
        Assert.StartsWith("feat: x", commits[0].Message);
    }

    [Fact]
    public async Task GetFile_TruncatesLongFiles_AndSkipsBinary()
    {
        using var server = new FakeScmServer();
        server.Handler = url => url.Contains("long.cs") ? (200, new string('x', 500)) : url.Contains("bin.dat") ? (200, "ab\0cd") : (404, "{}");
        var access = Access(ScmProvider.GitHub, server.Url);
        var repo = RepoLocation.Parse("https://x/acme/portal")!;
        var text = await _client.GetFileAsync(access, repo, "main", "long.cs", 100);
        Assert.StartsWith(new string('x', 100), text);
        Assert.Contains("cortado", text);
        Assert.Null(await _client.GetFileAsync(access, repo, "main", "bin.dat", 100));
    }

    [Fact]
    public async Task GitHub_EmptyRepository_HasNoCommits_AndAccessErrorsAreFriendly()
    {
        using var server = new FakeScmServer();
        server.Handler = url => url.Contains("/commits") ? (409, """{"message":"Git Repository is empty."}""") : url.Contains("/git/trees") ? (403, "{}") : (404, "{}");
        var access = Access(ScmProvider.GitHub, server.Url);
        var repo = RepoLocation.Parse("https://x/acme/portal")!;
        Assert.Empty(await _client.GetCommitsAsync(access, repo, "main", 5));
        var denied = await Assert.ThrowsAsync<ScmActivityException>(() => _client.GetTreeAsync(access, repo, "main"));
        Assert.Contains("Token recusado", denied.Message);
        var missing = await Assert.ThrowsAsync<ScmActivityException>(() => _client.GetOverviewAsync(access, repo));
        Assert.Contains("não encontrado", missing.Message);
    }

    [Fact]
    public async Task GitLab_PagesTheTree_AndReadsRawFiles()
    {
        using var server = new FakeScmServer();
        server.Handler = url =>
            System.Text.RegularExpressions.Regex.IsMatch(url, "/repository/tree.*&page=1$") ? (200, "[" + string.Join(",", Enumerable.Range(0, 100).Select(i => $$$"""{"path":"src/f{{{i}}}.py","type":"blob"}""")) + "]")
            : url.Contains("/repository/tree") && System.Text.RegularExpressions.Regex.IsMatch(url, "&page=2$") ? (200, """[{"path":"README.md","type":"blob"},{"path":"src","type":"tree"}]""")
            : url.Contains("/repository/files/src%2Ff1.py/raw") ? (200, "print('hi')")
            : url.Contains("/repository/commits") ? (200, """[{"id":"9999999999","author_name":"Carla","committed_date":"2026-10-01T00:00:00Z","message":"fix"}]""")
            : url.Contains("/languages") ? (200, """{"Python":90.5,"Shell":9.5}""")
            : url.Contains("/projects/grupo%2Fapi") ? (200, """{"description":"API","default_branch":"develop","archived":false,"topics":[],"last_activity_at":"2026-10-02T00:00:00Z"}""")
            : (404, "{}");
        var access = Access(ScmProvider.GitLab, server.Url);
        var repo = RepoLocation.Parse("https://gitlab.acme.com/grupo/api")!;
        var tree = await _client.GetTreeAsync(access, repo, "develop");
        Assert.Equal(101, tree.Files.Count);
        Assert.Equal("print('hi')", await _client.GetFileAsync(access, repo, "develop", "src/f1.py", 1000));
        Assert.Equal("Carla", (await _client.GetCommitsAsync(access, repo, "develop", 5))[0].Author);
        var overview = await _client.GetOverviewAsync(access, repo);
        Assert.Equal("develop", overview.DefaultBranch);
        Assert.True(overview.Languages["Python"] > overview.Languages["Shell"]);
    }

    [Fact]
    public async Task Gitea_Bitbucket_And_Azure_ReadTheirOwnShapes()
    {
        using var gitea = new FakeScmServer();
        gitea.Handler = url => url.Contains("/git/trees/main") ? (200, """{"truncated":false,"tree":[{"path":"main.go","type":"blob","size":300}]}""")
            : url.Contains("/commits") ? (200, """[{"sha":"aaaaaaa","author":{"login":"gil"},"commit":{"message":"m","committer":{"date":"2026-10-01T00:00:00Z"}}}]""")
            : url.Contains("/raw/main.go") ? (200, "package main")
            : (404, "{}");
        var g = RepoLocation.Parse($"{gitea.Url}/acme/svc")!;
        Assert.Equal("main.go", (await _client.GetTreeAsync(Access(ScmProvider.Gitea, gitea.Url), g, "main")).Files[0].Path);
        Assert.Equal("package main", await _client.GetFileAsync(Access(ScmProvider.Gitea, gitea.Url), g, "main", "main.go", 100));
        Assert.Equal("gil", (await _client.GetCommitsAsync(Access(ScmProvider.Gitea, gitea.Url), g, "main", 5))[0].Author);

        using var bb = new FakeScmServer();
        bb.Handler = url => url.Contains("/src/main/?max_depth") ? (200, """{"values":[{"path":"app.py","type":"commit_file","size":50},{"path":"lib","type":"commit_directory"}]}""")
            : url.Contains("/commits/main") ? (200, """{"values":[{"hash":"bbbbbbb","date":"2026-10-01T00:00:00Z","message":"msg","author":{"user":{"display_name":"Eva"}}}]}""") : (404, "{}");
        var b = RepoLocation.Parse("https://bitbucket.org/acme/svc")!;
        Assert.Equal(["app.py"], (await _client.GetTreeAsync(Access(ScmProvider.Bitbucket, bb.Url, "eva"), b, "main")).Files.Select(f => f.Path));
        Assert.Equal("Eva", (await _client.GetCommitsAsync(Access(ScmProvider.Bitbucket, bb.Url, "eva"), b, "main", 5))[0].Author);

        using var az = new FakeScmServer();
        az.Handler = url => url.Contains("/items?recursionLevel=Full") ? (200, """{"value":[{"path":"/","isFolder":true},{"path":"/src/a.ts","isFolder":false}]}""")
            : url.Contains("/commits?") ? (200, """{"value":[{"commitId":"ccccccc","author":{"name":"Fábio","date":"2026-10-01T00:00:00Z"},"comment":"c"}]}""") : (404, "{}");
        var a = RepoLocation.Parse("https://dev.azure.com/acme/proj/_git/repo")!;
        Assert.Equal(["src/a.ts"], (await _client.GetTreeAsync(Access(ScmProvider.AzureDevOps, az.Url), a, "main")).Files.Select(f => f.Path));
        Assert.Equal("Fábio", (await _client.GetCommitsAsync(Access(ScmProvider.AzureDevOps, az.Url), a, "main", 5))[0].Author);
    }
}
