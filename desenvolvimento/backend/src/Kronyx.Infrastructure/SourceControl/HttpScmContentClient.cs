using System.Net;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using Kronyx.Application.Ai.Repository;
using Kronyx.Application.SourceControl;
using Kronyx.Domain.SourceControl;
using static Kronyx.Infrastructure.SourceControl.ScmJson;

namespace Kronyx.Infrastructure.SourceControl;

/// <summary>Lê visão geral, árvore de arquivos, conteúdo de arquivos e commits na API de cada serviço.</summary>
public class HttpScmContentClient : IScmContentClient
{
    private static readonly HttpClient Http = new() { Timeout = Timeout.InfiniteTimeSpan };
    private const int MaxTreePages = 10;

    // ---------- visão geral ----------
    public async Task<RepoOverview> GetOverviewAsync(ScmConnectionAccess a, RepoLocation repo, CancellationToken ct = default)
    {
        switch (a.Provider)
        {
            case ScmProvider.GitHub:
            {
                var root = GitHubRoot(a, repo);
                var o = await JsonAsync(root, a, ct);
                var langs = await TryJsonAsync($"{root}/languages", a, ct);
                return new(Str(o, "description"), Str(o, "default_branch"), Languages(langs), Long(o, "size"), Bool(o, "archived"), Date(o, "created_at") is var c && c > DateTime.MinValue ? c : null,
                    Date(o, "pushed_at") is var p && p > DateTime.MinValue ? p : null, Str(Obj(o, "license"), "spdx_id"), Strings(o, "topics"), Int(o, "open_issues_count"));
            }
            case ScmProvider.GitLab:
            {
                var root = GitLabRoot(a, repo);
                var o = await JsonAsync($"{root}?license=true", a, ct);
                var langs = await TryJsonAsync($"{root}/languages", a, ct);
                return new(Str(o, "description"), Str(o, "default_branch"), Percentages(langs), null, Bool(o, "archived"), DateOrNull(o, "created_at"), DateOrNull(o, "last_activity_at"),
                    Str(Obj(o, "license"), "nickname"), Strings(o, "topics"), Int(o, "open_issues_count"));
            }
            case ScmProvider.Gitea:
            {
                var root = GiteaRoot(a, repo);
                var o = await JsonAsync(root, a, ct);
                var langs = await TryJsonAsync($"{root}/languages", a, ct);
                return new(Str(o, "description"), Str(o, "default_branch"), Languages(langs), Long(o, "size"), Bool(o, "archived"), DateOrNull(o, "created_at"), DateOrNull(o, "updated_at"), null, [], Int(o, "open_issues_count"));
            }
            case ScmProvider.Bitbucket:
            {
                var o = await JsonAsync(BitbucketRoot(a, repo), a, ct);
                var lang = Str(o, "language");
                return new(Str(o, "description"), Str(Obj(o, "mainbranch"), "name"), string.IsNullOrEmpty(lang) ? new Dictionary<string, long>() : new Dictionary<string, long> { [lang] = 1 },
                    Long(o, "size") is { } bytes ? bytes / 1024 : null, false, DateOrNull(o, "created_on"), DateOrNull(o, "updated_on"), null, [], null);
            }
            case ScmProvider.AzureDevOps:
            {
                var o = await JsonAsync($"{AzureRoot(a, repo)}?api-version=7.1", a, ct);
                return new(null, BranchName(Str(o, "defaultBranch")), new Dictionary<string, long>(), Long(o, "size") is { } b ? b / 1024 : null, Bool(o, "isDisabled"), null, null, null, [], null);
            }
            default: throw Unsupported();
        }
    }

    // ---------- árvore ----------
    public async Task<RepoTree> GetTreeAsync(ScmConnectionAccess a, RepoLocation repo, string branch, CancellationToken ct = default)
    {
        var files = new List<RepoFile>();
        var truncated = false;
        switch (a.Provider)
        {
            case ScmProvider.GitHub:
            {
                var t = await JsonAsync($"{GitHubRoot(a, repo)}/git/trees/{Uri.EscapeDataString(branch)}?recursive=1", a, ct);
                files.AddRange(Items(t, "tree").Where(i => Str(i, "type") == "blob").Select(i => new RepoFile(Str(i, "path") ?? "", Long(i, "size"))));
                truncated = Bool(t, "truncated");
                break;
            }
            case ScmProvider.GitLab:
            {
                for (var page = 1; page <= 20; page++)
                {
                    var t = await JsonAsync($"{GitLabRoot(a, repo)}/repository/tree?recursive=true&per_page=100&ref={Uri.EscapeDataString(branch)}&page={page}", a, ct);
                    var items = Items(t, null).ToList();
                    files.AddRange(items.Where(i => Str(i, "type") == "blob").Select(i => new RepoFile(Str(i, "path") ?? "", null)));
                    if (items.Count < 100) break;
                    if (page == 20) truncated = true;
                }
                break;
            }
            case ScmProvider.Gitea:
            {
                for (var page = 1; page <= MaxTreePages; page++)
                {
                    var t = await JsonAsync($"{GiteaRoot(a, repo)}/git/trees/{Uri.EscapeDataString(branch)}?recursive=true&per_page=1000&page={page}", a, ct);
                    var items = Items(t, "tree").ToList();
                    files.AddRange(items.Where(i => Str(i, "type") == "blob").Select(i => new RepoFile(Str(i, "path") ?? "", Long(i, "size"))));
                    if (!Bool(t, "truncated")) break;
                    if (page == MaxTreePages) truncated = true;
                }
                break;
            }
            case ScmProvider.Bitbucket:
            {
                var url = $"{BitbucketRoot(a, repo)}/src/{Uri.EscapeDataString(branch)}/?max_depth=12&pagelen=100&fields=values.path,values.type,values.size,next";
                for (var page = 1; url is not null && page <= MaxTreePages; page++)
                {
                    var t = await JsonAsync(url, a, ct);
                    files.AddRange(Items(t, "values").Where(i => Str(i, "type") == "commit_file").Select(i => new RepoFile(Str(i, "path") ?? "", Long(i, "size"))));
                    url = Str(t, "next");
                    if (url is not null && page == MaxTreePages) truncated = true;
                }
                break;
            }
            case ScmProvider.AzureDevOps:
            {
                var t = await JsonAsync($"{AzureRoot(a, repo)}/items?recursionLevel=Full&versionDescriptor.version={Uri.EscapeDataString(branch)}&api-version=7.1", a, ct);
                files.AddRange(Items(t, "value").Where(i => !Bool(i, "isFolder") && Str(i, "gitObjectType") != "tree").Select(i => new RepoFile((Str(i, "path") ?? "").TrimStart('/'), null)));
                break;
            }
            default: throw Unsupported();
        }
        return new(files.Where(f => f.Path.Length > 0).ToList(), truncated);
    }

    // ---------- arquivo ----------
    public async Task<string?> GetFileAsync(ScmConnectionAccess a, RepoLocation repo, string branch, string path, int maxChars, CancellationToken ct = default)
    {
        var encodedPath = string.Join('/', path.Split('/').Select(Uri.EscapeDataString));
        var url = a.Provider switch
        {
            ScmProvider.GitHub => $"{GitHubRoot(a, repo)}/contents/{encodedPath}?ref={Uri.EscapeDataString(branch)}",
            ScmProvider.GitLab => $"{GitLabRoot(a, repo)}/repository/files/{Uri.EscapeDataString(path)}/raw?ref={Uri.EscapeDataString(branch)}",
            ScmProvider.Gitea => $"{GiteaRoot(a, repo)}/raw/{encodedPath}?ref={Uri.EscapeDataString(branch)}",
            ScmProvider.Bitbucket => $"{BitbucketRoot(a, repo)}/src/{Uri.EscapeDataString(branch)}/{encodedPath}",
            ScmProvider.AzureDevOps => $"{AzureRoot(a, repo)}/items?path=/{Uri.EscapeDataString(path)}&$format=text&versionDescriptor.version={Uri.EscapeDataString(branch)}&api-version=7.1",
            _ => throw Unsupported(),
        };
        var accept = a.Provider == ScmProvider.GitHub ? "application/vnd.github.raw+json" : "text/plain";
        var (status, body) = await SendAsync(url, a, accept, ct);
        if (status == HttpStatusCode.NotFound) return null;
        if (!status.IsSuccess()) throw Failure(status);
        if (body is null || body.Contains('\0')) return null; // binário
        return body.Length > maxChars ? body[..maxChars] + "\n… (arquivo cortado)" : body;
    }

    // ---------- commits ----------
    public async Task<IReadOnlyList<RepoCommit>> GetCommitsAsync(ScmConnectionAccess a, RepoLocation repo, string branch, int take, CancellationToken ct = default)
    {
        var b = Uri.EscapeDataString(branch);
        switch (a.Provider)
        {
            case ScmProvider.GitHub:
            {
                var list = await JsonAsync($"{GitHubRoot(a, repo)}/commits?sha={b}&per_page={take}", a, ct, emptyOn: HttpStatusCode.Conflict);
                return Items(list, null).Select(c => new RepoCommit(Str(c, "sha") ?? "", Str(Obj(c, "author"), "login") ?? Str(Obj(Obj(c, "commit"), "author"), "name") ?? "—",
                    Date(Obj(Obj(c, "commit"), "author"), "date"), Str(Obj(c, "commit"), "message") ?? "")).ToList();
            }
            case ScmProvider.GitLab:
            {
                var list = await JsonAsync($"{GitLabRoot(a, repo)}/repository/commits?ref_name={b}&per_page={take}", a, ct);
                return Items(list, null).Select(c => new RepoCommit(Str(c, "id") ?? "", Str(c, "author_name") ?? "—", Date(c, "committed_date"), Str(c, "message") ?? Str(c, "title") ?? "")).ToList();
            }
            case ScmProvider.Gitea:
            {
                var list = await JsonAsync($"{GiteaRoot(a, repo)}/commits?sha={b}&limit={take}&stat=false", a, ct, emptyOn: HttpStatusCode.Conflict);
                return Items(list, null).Select(c => new RepoCommit(Str(c, "sha") ?? "", Str(Obj(c, "author"), "login") ?? Str(Obj(Obj(c, "commit"), "author"), "name") ?? "—",
                    Date(Obj(Obj(c, "commit"), "committer"), "date"), Str(Obj(c, "commit"), "message") ?? "")).ToList();
            }
            case ScmProvider.Bitbucket:
            {
                var list = await JsonAsync($"{BitbucketRoot(a, repo)}/commits/{b}?pagelen={Math.Min(take, 100)}", a, ct);
                return Items(list, "values").Select(c => new RepoCommit(Str(c, "hash") ?? "", Str(Obj(Obj(c, "author"), "user"), "display_name") ?? Str(Obj(c, "author"), "raw") ?? "—", Date(c, "date"), Str(c, "message") ?? "")).ToList();
            }
            case ScmProvider.AzureDevOps:
            {
                var list = await JsonAsync($"{AzureRoot(a, repo)}/commits?searchCriteria.itemVersion.version={b}&searchCriteria.$top={take}&api-version=7.1", a, ct);
                return Items(list, "value").Select(c => new RepoCommit(Str(c, "commitId") ?? "", Str(Obj(c, "author"), "name") ?? "—", Date(Obj(c, "author"), "date"), Str(c, "comment") ?? "")).ToList();
            }
            default: throw Unsupported();
        }
    }

    // ---------- endereços ----------
    private static string GitHubRoot(ScmConnectionAccess a, RepoLocation r)
        => $"{ScmApiRoots.GitHub(a.BaseUrl)}/repos/{Uri.EscapeDataString(Owner(r))}/{Uri.EscapeDataString(r.Segments[1])}";
    private static string GitLabRoot(ScmConnectionAccess a, RepoLocation r) => $"{ScmApiRoots.GitLab(a.BaseUrl)}/projects/{Uri.EscapeDataString(r.Path)}";
    private static string GiteaRoot(ScmConnectionAccess a, RepoLocation r)
        => $"{ScmApiRoots.Gitea(string.IsNullOrWhiteSpace(a.BaseUrl) ? $"https://{r.Host}" : a.BaseUrl)}/repos/{Uri.EscapeDataString(Owner(r))}/{Uri.EscapeDataString(r.Segments[1])}";
    private static string BitbucketRoot(ScmConnectionAccess a, RepoLocation r)
        => $"{ScmApiRoots.Bitbucket(a.BaseUrl)}/repositories/{Uri.EscapeDataString(Owner(r))}/{Uri.EscapeDataString(r.Segments[1])}";
    private static string AzureRoot(ScmConnectionAccess a, RepoLocation r)
    {
        var (org, project, name) = AzureParts(r) ?? throw new ScmActivityException("Endereço do Azure DevOps não reconhecido. Use https://dev.azure.com/organização/projeto/_git/repositório.");
        return $"{ScmApiRoots.AzureDevOps(a.BaseUrl)}/{Uri.EscapeDataString(org)}/{Uri.EscapeDataString(project)}/_apis/git/repositories/{Uri.EscapeDataString(name)}";
    }

    private static string Owner(RepoLocation r)
        => r.Segments.Count >= 2 ? r.Segments[0] : throw new ScmActivityException("O endereço do repositório precisa ter o formato servidor/dono/repositório.");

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

    // ---------- HTTP ----------
    private static AuthenticationHeaderValue Auth(ScmConnectionAccess a) => a.Provider switch
    {
        ScmProvider.Bitbucket => new("Basic", Convert.ToBase64String(Encoding.UTF8.GetBytes($"{a.Username}:{a.Token}"))),
        ScmProvider.AzureDevOps => new("Basic", Convert.ToBase64String(Encoding.UTF8.GetBytes($":{a.Token}"))),
        ScmProvider.Gitea => new("token", a.Token),
        _ => new("Bearer", a.Token),
    };

    private static async Task<(HttpStatusCode Status, string? Body)> SendAsync(string url, ScmConnectionAccess a, string accept, CancellationToken ct)
    {
        try
        {
            using var cts = CancellationTokenSource.CreateLinkedTokenSource(ct);
            cts.CancelAfter(TimeSpan.FromSeconds(20));
            using var request = new HttpRequestMessage(HttpMethod.Get, url);
            request.Headers.Authorization = Auth(a);
            request.Headers.UserAgent.ParseAdd("Kronyx");
            request.Headers.Accept.ParseAdd(accept);
            using var response = await Http.SendAsync(request, cts.Token);
            return (response.StatusCode, response.IsSuccessStatusCode ? await response.Content.ReadAsStringAsync(cts.Token) : null);
        }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested) { throw new ScmActivityException("Tempo esgotado (20 s) ao consultar o serviço."); }
        catch (HttpRequestException e) { throw new ScmActivityException($"Não foi possível conectar: {e.Message}"); }
    }

    private static async Task<JsonElement?> JsonAsync(string url, ScmConnectionAccess a, CancellationToken ct, HttpStatusCode? emptyOn = null)
    {
        var (status, body) = await SendAsync(url, a, "application/json", ct);
        if (emptyOn is { } e && status == e) return null;
        if (!status.IsSuccess()) throw Failure(status);
        try { using var doc = JsonDocument.Parse(body ?? "null"); return doc.RootElement.Clone(); }
        catch (JsonException) { throw new ScmActivityException("Resposta inesperada do serviço."); }
    }

    /// <summary>Informação opcional (ex.: linguagens): falhar não impede a análise.</summary>
    private static async Task<JsonElement?> TryJsonAsync(string url, ScmConnectionAccess a, CancellationToken ct)
    {
        try { return await JsonAsync(url, a, ct); } catch (ScmActivityException) { return null; }
    }

    private static ScmActivityException Failure(HttpStatusCode status) => status switch
    {
        HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden or HttpStatusCode.NonAuthoritativeInformation => new("Token recusado ou sem permissão de leitura no repositório."),
        HttpStatusCode.NotFound => new("Repositório (ou branch) não encontrado. Confira o endereço e se o token tem acesso de leitura ao código."),
        _ => new($"O serviço respondeu {(int)status}."),
    };

    private static ScmActivityException Unsupported() => new("Este tipo de servidor não permite ler o código do repositório.");

    // ---------- JSON ----------
    private static IEnumerable<JsonElement> Items(JsonElement? e, string? property)
    {
        var array = property is null ? e : e is { ValueKind: JsonValueKind.Object } o && o.TryGetProperty(property, out var v) ? v : (JsonElement?)null;
        return array is { ValueKind: JsonValueKind.Array } arr ? arr.EnumerateArray().ToList() : [];
    }

    private static bool Bool(JsonElement? e, string name) => e is { ValueKind: JsonValueKind.Object } o && o.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.True;
    private static long? Long(JsonElement? e, string name) => e is { ValueKind: JsonValueKind.Object } o && o.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.Number && v.TryGetInt64(out var l) ? l : null;
    private static int? Int(JsonElement? e, string name) => Long(e, name) is { } l ? (int)Math.Min(l, int.MaxValue) : null;
    private static DateTime? DateOrNull(JsonElement? e, string name) => Date(e, name) is var d && d > DateTime.MinValue ? d : null;
    private static IReadOnlyList<string> Strings(JsonElement? e, string name)
        => e is { ValueKind: JsonValueKind.Object } o && o.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.Array ? v.EnumerateArray().Where(x => x.ValueKind == JsonValueKind.String).Select(x => x.GetString()!).ToList() : [];

    private static IReadOnlyDictionary<string, long> Languages(JsonElement? e)
        => e is { ValueKind: JsonValueKind.Object } o ? o.EnumerateObject().Where(p => p.Value.ValueKind == JsonValueKind.Number).ToDictionary(p => p.Name, p => p.Value.GetInt64()) : new Dictionary<string, long>();

    /// <summary>O GitLab informa porcentagens; viram pesos proporcionais (x100) para o mesmo cálculo dos bytes.</summary>
    private static IReadOnlyDictionary<string, long> Percentages(JsonElement? e)
        => e is { ValueKind: JsonValueKind.Object } o ? o.EnumerateObject().Where(p => p.Value.ValueKind == JsonValueKind.Number).ToDictionary(p => p.Name, p => (long)(p.Value.GetDouble() * 100)) : new Dictionary<string, long>();

    private static string? BranchName(string? gitRef) => gitRef is null ? null : gitRef.StartsWith("refs/heads/", StringComparison.Ordinal) ? gitRef["refs/heads/".Length..] : gitRef;
}

internal static class HttpStatusExtensions
{
    public static bool IsSuccess(this HttpStatusCode s) => (int)s is >= 200 and < 300 && s != HttpStatusCode.NonAuthoritativeInformation;
}
