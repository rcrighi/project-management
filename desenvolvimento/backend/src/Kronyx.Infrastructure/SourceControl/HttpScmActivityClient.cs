using System.Net;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using Kronyx.Application.SourceControl;
using Kronyx.Domain.SourceControl;
using static Kronyx.Infrastructure.SourceControl.ScmJson;

namespace Kronyx.Infrastructure.SourceControl;

/// <summary>Descobre o último envio de código consultando a API de cada serviço.</summary>
public class HttpScmActivityClient : IScmActivityClient
{
    private static readonly HttpClient Http = new() { Timeout = Timeout.InfiniteTimeSpan };
    private static readonly TimeSpan Timeout10 = TimeSpan.FromSeconds(10);

    public Task<ScmLastPush?> GetLastPushAsync(ScmConnectionAccess a, RepoLocation repo, string? branch, CancellationToken ct = default)
        => a.Provider switch
        {
            ScmProvider.GitHub => GitHubAsync(a, repo, branch, ct),
            ScmProvider.GitLab => GitLabAsync(a, repo, branch, ct),
            ScmProvider.Bitbucket => BitbucketAsync(a, repo, branch, ct),
            ScmProvider.AzureDevOps => AzureAsync(a, repo, branch, ct),
            ScmProvider.Gitea => GiteaAsync(a, repo, branch, ct),
            _ => throw new ScmActivityException("Este tipo de servidor não permite consultar a atividade do repositório."),
        };

    // ---- GitHub: eventos de push (quem enviou e para qual branch); sem eventos, o último commit da branch padrão ----
    private async Task<ScmLastPush?> GitHubAsync(ScmConnectionAccess a, RepoLocation repo, string? branch, CancellationToken ct)
    {
        var (owner, name) = OwnerAndName(repo);
        var root = $"{ScmApiRoots.GitHub(a.BaseUrl)}/repos/{Uri.EscapeDataString(owner)}/{Uri.EscapeDataString(name)}";
        var auth = new AuthenticationHeaderValue("Bearer", a.Token);

        if (string.IsNullOrEmpty(branch) && await GetAsync($"{root}/events?per_page=30", auth, ct) is { ValueKind: JsonValueKind.Array } events)
            foreach (var e in events.EnumerateArray().Where(e => Str(e, "type") == "PushEvent"))
            {
                var payload = Obj(e, "payload");
                var commits = payload is { } p && p.TryGetProperty("commits", out var cs) && cs.ValueKind == JsonValueKind.Array ? cs.EnumerateArray().ToList() : [];
                return new(Date(e, "created_at"), Str(Obj(e, "actor"), "display_login") ?? Str(Obj(e, "actor"), "login") ?? "—",
                    BranchName(Str(payload, "ref")), commits.Count > 0 ? FirstLine(Str(commits[^1], "message")) : null, Short(Str(payload, "head")));
            }

        if (string.IsNullOrEmpty(branch))
            branch = Str(await GetAsync(root, auth, ct), "default_branch");
        var list = await GetAsync($"{root}/commits?sha={Uri.EscapeDataString(branch ?? "")}&per_page=1", auth, ct, emptyStatuses: [HttpStatusCode.Conflict]);
        if (list is not { ValueKind: JsonValueKind.Array } || list.Value.GetArrayLength() == 0) return null;
        var c = list.Value[0];
        var commit = Obj(c, "commit");
        return new(Date(Obj(commit, "committer"), "date"), Str(Obj(c, "author"), "login") ?? Str(Obj(commit, "author"), "name") ?? "—",
            branch ?? "—", FirstLine(Str(commit, "message")), Short(Str(c, "sha")));
    }

    // ---- GitLab ----
    private async Task<ScmLastPush?> GitLabAsync(ScmConnectionAccess a, RepoLocation repo, string? branch, CancellationToken ct)
    {
        var root = $"{ScmApiRoots.GitLab(a.BaseUrl)}/projects/{Uri.EscapeDataString(repo.Path)}";
        var auth = new AuthenticationHeaderValue("Bearer", a.Token);

        if (string.IsNullOrEmpty(branch))
        {
            if (await GetAsync($"{root}/events?action=pushed&per_page=1", auth, ct) is { ValueKind: JsonValueKind.Array } events && events.GetArrayLength() > 0)
            {
                var e = events[0];
                var push = Obj(e, "push_data");
                var author = Obj(e, "author");
                return new(Date(e, "created_at"), Str(author, "username") ?? Str(author, "name") ?? "—", Str(push, "ref") ?? "—", FirstLine(Str(push, "commit_title")), Short(Str(push, "commit_to")));
            }
            // sem eventos de push (instâncias que não os guardam): a branch com o commit mais recente
            if (await GetAsync($"{root}/repository/branches?per_page=100", auth, ct) is not { ValueKind: JsonValueKind.Array } branches || branches.GetArrayLength() == 0) return null;
            var latest = branches.EnumerateArray().OrderByDescending(b => Date(Obj(b, "commit"), "committed_date")).First();
            var lc = Obj(latest, "commit");
            return new(Date(lc, "committed_date"), Str(lc, "author_name") ?? "—", Str(latest, "name") ?? "—", FirstLine(Str(lc, "title")), Short(Str(lc, "id")));
        }

        if (await GetAsync($"{root}/repository/commits?ref_name={Uri.EscapeDataString(branch)}&per_page=1", auth, ct) is not { ValueKind: JsonValueKind.Array } commits || commits.GetArrayLength() == 0) return null;
        var c = commits[0];
        return new(Date(c, "committed_date"), Str(c, "author_name") ?? "—", branch, FirstLine(Str(c, "title")), Short(Str(c, "id")));
    }

    // ---- Bitbucket Cloud ----
    private async Task<ScmLastPush?> BitbucketAsync(ScmConnectionAccess a, RepoLocation repo, string? branch, CancellationToken ct)
    {
        var (workspace, slug) = OwnerAndName(repo);
        var root = $"{ScmApiRoots.Bitbucket(a.BaseUrl)}/repositories/{Uri.EscapeDataString(workspace)}/{Uri.EscapeDataString(slug)}";
        var auth = Basic(a.Username, a.Token);

        if (string.IsNullOrEmpty(branch))
        {
            if (await GetAsync($"{root}/refs/branches?sort=-target.date&pagelen=1", auth, ct) is not { } refs || First(refs, "values") is not { } top) return null;
            var target = Obj(top, "target");
            return new(Date(target, "date"), BitbucketAuthor(target), Str(top, "name") ?? "—", FirstLine(Str(target, "message")), Short(Str(target, "hash")));
        }
        if (await GetAsync($"{root}/commits/{Uri.EscapeDataString(branch)}?pagelen=1", auth, ct) is not { } commits || First(commits, "values") is not { } c) return null;
        return new(Date(c, "date"), BitbucketAuthor(c), branch, FirstLine(Str(c, "message")), Short(Str(c, "hash")));
    }

    private static string BitbucketAuthor(JsonElement? commit)
        => Str(Obj(Obj(commit, "author"), "user"), "display_name") ?? Str(Obj(commit, "author"), "raw") ?? "—";

    // ---- Azure DevOps: a lista de pushes já traz quem enviou e a branch ----
    private async Task<ScmLastPush?> AzureAsync(ScmConnectionAccess a, RepoLocation repo, string? branch, CancellationToken ct)
    {
        var (org, project, name) = AzureParts(repo) ?? throw new ScmActivityException("Endereço do Azure DevOps não reconhecido. Use https://dev.azure.com/organização/projeto/_git/repositório.");
        var url = $"{ScmApiRoots.AzureDevOps(a.BaseUrl)}/{Uri.EscapeDataString(org)}/{Uri.EscapeDataString(project)}/_apis/git/repositories/{Uri.EscapeDataString(name)}/pushes?$top=1&includeRefUpdates=true&api-version=7.1";
        if (!string.IsNullOrEmpty(branch)) url += $"&searchCriteria.refName={Uri.EscapeDataString("refs/heads/" + branch)}";
        if (await GetAsync(url, Basic(string.Empty, a.Token), ct) is not { } result || First(result, "value") is not { } push) return null;
        var update = First(push, "refUpdates");
        return new(Date(push, "date"), Str(Obj(push, "pushedBy"), "displayName") ?? "—", branch ?? BranchName(Str(update, "name")), null, Short(Str(update, "newObjectId")));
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

    // ---- Gitea / Forgejo ----
    private async Task<ScmLastPush?> GiteaAsync(ScmConnectionAccess a, RepoLocation repo, string? branch, CancellationToken ct)
    {
        var (owner, name) = OwnerAndName(repo);
        var root = $"{ScmApiRoots.Gitea(string.IsNullOrWhiteSpace(a.BaseUrl) ? $"https://{repo.Host}" : a.BaseUrl)}/repos/{Uri.EscapeDataString(owner)}/{Uri.EscapeDataString(name)}";
        var auth = new AuthenticationHeaderValue("token", a.Token);

        if (string.IsNullOrEmpty(branch))
        {
            if (await GetAsync($"{root}/branches?limit=50", auth, ct) is not { ValueKind: JsonValueKind.Array } branches || branches.GetArrayLength() == 0) return null;
            var latest = branches.EnumerateArray().OrderByDescending(b => Date(Obj(b, "commit"), "timestamp")).First();
            var c = Obj(latest, "commit");
            return new(Date(c, "timestamp"), Str(Obj(c, "author"), "username") ?? Str(Obj(c, "author"), "name") ?? "—", Str(latest, "name") ?? "—", FirstLine(Str(c, "message")), Short(Str(c, "id")));
        }
        if (await GetAsync($"{root}/commits?sha={Uri.EscapeDataString(branch)}&limit=1&stat=false", auth, ct) is not { ValueKind: JsonValueKind.Array } commits || commits.GetArrayLength() == 0) return null;
        var first = commits[0];
        var commit = Obj(first, "commit");
        return new(Date(Obj(commit, "committer"), "date"), Str(Obj(first, "author"), "login") ?? Str(Obj(commit, "author"), "name") ?? "—", branch, FirstLine(Str(commit, "message")), Short(Str(first, "sha")));
    }

    // ---- utilitários ----

    private static (string Owner, string Name) OwnerAndName(RepoLocation repo)
        => repo.Segments.Count >= 2 ? (repo.Segments[0], repo.Segments[1]) : throw new ScmActivityException("O endereço do repositório precisa ter o formato servidor/dono/repositório.");

    private static AuthenticationHeaderValue Basic(string? user, string secret)
        => new("Basic", Convert.ToBase64String(Encoding.UTF8.GetBytes($"{user}:{secret}")));

    private static async Task<JsonElement?> GetAsync(string url, AuthenticationHeaderValue auth, CancellationToken ct, HttpStatusCode[]? emptyStatuses = null)
    {
        try
        {
            using var cts = CancellationTokenSource.CreateLinkedTokenSource(ct);
            cts.CancelAfter(Timeout10);
            using var request = new HttpRequestMessage(HttpMethod.Get, url);
            request.Headers.Authorization = auth;
            request.Headers.UserAgent.ParseAdd("Kronyx");
            request.Headers.Accept.ParseAdd("application/json");
            using var response = await Http.SendAsync(request, cts.Token);
            if (emptyStatuses?.Contains(response.StatusCode) == true) return null;
            if (response.StatusCode is HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden or HttpStatusCode.NonAuthoritativeInformation)
                throw new ScmActivityException("Token recusado ou sem permissão de leitura no repositório.");
            if (response.StatusCode == HttpStatusCode.NotFound) throw new ScmActivityException("Repositório (ou branch) não encontrado. Confira o endereço e se o token tem acesso de leitura a ele (repositórios privados retornam \"não encontrado\" quando o token não tem permissão).");
            if (!response.IsSuccessStatusCode) throw new ScmActivityException($"O serviço respondeu {(int)response.StatusCode} {response.ReasonPhrase}.");
            using var doc = JsonDocument.Parse(await response.Content.ReadAsStringAsync(cts.Token));
            return doc.RootElement.Clone();
        }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested) { throw new ScmActivityException("Tempo esgotado (10 s) ao consultar o serviço."); }
        catch (HttpRequestException e) { throw new ScmActivityException($"Não foi possível conectar: {e.Message}"); }
        catch (JsonException) { throw new ScmActivityException("Resposta inesperada do serviço."); }
    }

    private static string BranchName(string? gitRef)
        => string.IsNullOrEmpty(gitRef) ? "—" : gitRef.StartsWith("refs/heads/", StringComparison.Ordinal) ? gitRef["refs/heads/".Length..] : gitRef;

    private static string? FirstLine(string? text) => string.IsNullOrWhiteSpace(text) ? null : text.Split('\n')[0].Trim();

    private static string? Short(string? sha) => string.IsNullOrEmpty(sha) ? null : sha[..Math.Min(7, sha.Length)];
}
