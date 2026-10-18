using System.Diagnostics;
using System.Net;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using Kronyx.Application.SourceControl;
using Kronyx.Domain.SourceControl;

namespace Kronyx.Infrastructure.SourceControl;

/// <summary>Consulta o usuário autenticado na API de cada serviço para validar endereço e token.</summary>
public class HttpScmConnectionTester : IScmConnectionTester
{
    // Um único HttpClient reaproveita conexões; o limite de tempo é aplicado por chamada.
    private static readonly HttpClient Http = new() { Timeout = Timeout.InfiniteTimeSpan };

    public async Task<ScmTestResult> TestAsync(ScmProvider provider, string? baseUrl, string? username, string? organization, string token, CancellationToken ct = default)
    {
        var sw = Stopwatch.StartNew();
        try
        {
            using var cts = CancellationTokenSource.CreateLinkedTokenSource(ct);
            cts.CancelAfter(TimeSpan.FromSeconds(10));
            using var request = BuildRequest(provider, baseUrl, username, organization, token);
            using var response = await Http.SendAsync(request, cts.Token);
            var body = await response.Content.ReadAsStringAsync(cts.Token);
            var ms = (int)sw.ElapsedMilliseconds;
            // O Azure DevOps responde 203 (página de login) quando o token é inválido.
            if (!response.IsSuccessStatusCode || response.StatusCode == HttpStatusCode.NonAuthoritativeInformation)
                return new(false, response.StatusCode is HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden or HttpStatusCode.NonAuthoritativeInformation
                    ? "Token recusado pelo serviço." : $"O serviço respondeu {(int)response.StatusCode} {response.ReasonPhrase}.", ms, null);
            var account = AccountOf(provider, body);
            return new(true, account is null ? "Conexão estabelecida." : $"Conexão estabelecida como {account}.", ms, account);
        }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested)
        {
            return new(false, "Tempo esgotado (10 s) ao conectar.", (int)sw.ElapsedMilliseconds, null);
        }
        catch (HttpRequestException e)
        {
            return new(false, $"Não foi possível conectar: {e.Message}", (int)sw.ElapsedMilliseconds, null);
        }
    }

    private static HttpRequestMessage BuildRequest(ScmProvider provider, string? baseUrl, string? username, string? organization, string token)
    {
        var root = (baseUrl ?? string.Empty).TrimEnd('/');
        string url;
        AuthenticationHeaderValue auth;
        switch (provider)
        {
            case ScmProvider.GitHub:
                url = $"{ScmApiRoots.GitHub(baseUrl)}/user";
                auth = new("Bearer", token);
                break;
            case ScmProvider.GitLab:
                url = $"{ScmApiRoots.GitLab(baseUrl)}/user";
                auth = new("Bearer", token);
                break;
            case ScmProvider.Bitbucket:
                url = $"{ScmApiRoots.Bitbucket(baseUrl)}/user";
                auth = Basic(username, token);
                break;
            case ScmProvider.AzureDevOps:
                url = $"{ScmApiRoots.AzureDevOps(baseUrl)}/{Uri.EscapeDataString(organization ?? string.Empty)}/_apis/projects?$top=1&api-version=7.1";
                auth = Basic(string.Empty, token);
                break;
            case ScmProvider.Gitea:
                url = $"{ScmApiRoots.Gitea(baseUrl)}/user";
                auth = new("token", token);
                break;
            default:
                url = root;
                auth = new("Bearer", token);
                break;
        }
        var request = new HttpRequestMessage(HttpMethod.Get, url);
        request.Headers.Authorization = auth;
        request.Headers.UserAgent.ParseAdd("Kronyx");
        request.Headers.Accept.ParseAdd("application/json");
        return request;
    }

    private static AuthenticationHeaderValue Basic(string? user, string secret)
        => new("Basic", Convert.ToBase64String(Encoding.UTF8.GetBytes($"{user}:{secret}")));

    private static string? AccountOf(ScmProvider provider, string body)
    {
        try
        {
            using var doc = JsonDocument.Parse(body);
            var root = doc.RootElement;
            if (root.ValueKind != JsonValueKind.Object) return null;
            string? Str(string name) => root.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() : null;
            return provider switch
            {
                ScmProvider.GitHub => Str("login"),
                ScmProvider.GitLab => Str("username"),
                ScmProvider.Bitbucket => Str("display_name") ?? Str("username"),
                ScmProvider.Gitea => Str("login") ?? Str("username"),
                _ => null,
            };
        }
        catch (JsonException) { return null; }
    }
}
