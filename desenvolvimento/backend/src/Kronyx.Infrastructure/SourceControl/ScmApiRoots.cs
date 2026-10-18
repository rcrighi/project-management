using Kronyx.Domain.SourceControl;

namespace Kronyx.Infrastructure.SourceControl;

/// <summary>
/// Endereço da API de cada serviço a partir do "endereço do servidor" da conexão. Quem informa o endereço público
/// (ex.: https://github.com) deve funcionar como quem deixa em branco; só servidores próprios usam a API do próprio servidor.
/// </summary>
public static class ScmApiRoots
{
    public static string GitHub(string? baseUrl)
    {
        var root = Trim(baseUrl);
        if (root.Length == 0 || HostIs(root, "github.com", "www.github.com", "api.github.com")) return "https://api.github.com";
        return root.EndsWith("/api/v3", StringComparison.OrdinalIgnoreCase) ? root : $"{root}/api/v3"; // GitHub Enterprise Server
    }

    public static string GitLab(string? baseUrl)
    {
        var root = Trim(baseUrl);
        if (root.Length == 0) return "https://gitlab.com/api/v4";
        return root.EndsWith("/api/v4", StringComparison.OrdinalIgnoreCase) ? root : $"{root}/api/v4";
    }

    public static string Bitbucket(string? baseUrl)
    {
        var root = Trim(baseUrl);
        if (root.Length == 0 || HostIs(root, "bitbucket.org", "www.bitbucket.org", "api.bitbucket.org")) return "https://api.bitbucket.org/2.0";
        return root.EndsWith("/2.0", StringComparison.OrdinalIgnoreCase) ? root : $"{root}/2.0";
    }

    public static string AzureDevOps(string? baseUrl)
    {
        var root = Trim(baseUrl);
        return root.Length == 0 || HostIs(root, "www.dev.azure.com") ? "https://dev.azure.com" : root;
    }

    public static string Gitea(string? baseUrl)
    {
        var root = Trim(baseUrl);
        return root.EndsWith("/api/v1", StringComparison.OrdinalIgnoreCase) ? root : $"{root}/api/v1";
    }

    private static string Trim(string? url) => (url ?? string.Empty).Trim().TrimEnd('/');

    private static bool HostIs(string url, params string[] hosts)
        => Uri.TryCreate(url, UriKind.Absolute, out var uri) && hosts.Contains(uri.Host, StringComparer.OrdinalIgnoreCase);
}
