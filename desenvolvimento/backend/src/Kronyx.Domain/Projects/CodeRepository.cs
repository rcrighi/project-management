using Kronyx.Domain.Common;

namespace Kronyx.Domain.Projects;

public enum RepositoryProvider { GitHub, GitLab, Bitbucket, AzureDevOps, Other }

/// <summary>Repositório de código do projeto (guardado junto do cadastro do projeto).</summary>
public class CodeRepository
{
    public string Name { get; private set; } = string.Empty;
    public string Url { get; private set; } = string.Empty;
    public string Branch { get; private set; } = string.Empty;

    private CodeRepository() { }

    public RepositoryProvider Provider => ProviderOf(Url);

    public static CodeRepository Create(string? name, string? url, string? branch)
    {
        var u = (url ?? string.Empty).Trim();
        if (u.Length == 0) throw new DomainException("O endereço do repositório é obrigatório.");
        if (u.Length > 500) throw new DomainException("O endereço do repositório deve ter no máximo 500 caracteres.");
        if (!IsValidUrl(u)) throw new DomainException($"Endereço de repositório inválido: \"{u}\". Use http(s)://, ssh:// ou git@host:caminho.");

        var n = (name ?? string.Empty).Trim();
        if (n.Length == 0) n = NameFromUrl(u);
        if (n.Length > 100) throw new DomainException("O nome do repositório deve ter no máximo 100 caracteres.");
        var b = (branch ?? string.Empty).Trim();
        if (b.Length > 100) throw new DomainException("A branch deve ter no máximo 100 caracteres.");
        return new CodeRepository { Name = n, Url = u, Branch = b };
    }

    /// <summary>Valida a lista inteira (sem limite de quantidade): endereços repetidos não são aceitos.</summary>
    public static List<CodeRepository> CreateMany(IEnumerable<(string? Name, string? Url, string? Branch)> items)
    {
        var list = items.Select(i => Create(i.Name, i.Url, i.Branch)).ToList();
        var dup = list.GroupBy(r => Normalize(r.Url), StringComparer.OrdinalIgnoreCase).FirstOrDefault(g => g.Count() > 1);
        if (dup is not null) throw new DomainException($"O repositório \"{dup.First().Url}\" foi informado mais de uma vez.");
        return list;
    }

    private static string Normalize(string url) => url.TrimEnd('/').RemoveSuffix(".git");

    private static bool IsValidUrl(string u)
    {
        if (u.Any(char.IsWhiteSpace)) return false;
        if (Uri.TryCreate(u, UriKind.Absolute, out var uri) && uri.Scheme is "http" or "https" or "ssh" or "git")
            return !string.IsNullOrEmpty(uri.Host);
        // formato scp do git: usuario@host:caminho
        var at = u.IndexOf('@');
        var colon = u.IndexOf(':');
        return at > 0 && colon > at + 1 && colon < u.Length - 1;
    }

    private static string HostOf(string u)
    {
        if (Uri.TryCreate(u, UriKind.Absolute, out var uri) && !string.IsNullOrEmpty(uri.Host)) return uri.Host.ToLowerInvariant();
        var at = u.IndexOf('@');
        var colon = u.IndexOf(':');
        return at >= 0 && colon > at ? u[(at + 1)..colon].ToLowerInvariant() : string.Empty;
    }

    public static RepositoryProvider ProviderOf(string url)
    {
        var host = HostOf(url);
        if (host.Contains("github")) return RepositoryProvider.GitHub;
        if (host.Contains("gitlab")) return RepositoryProvider.GitLab;
        if (host.Contains("bitbucket")) return RepositoryProvider.Bitbucket;
        if (host.Contains("dev.azure.com") || host.Contains("visualstudio.com")) return RepositoryProvider.AzureDevOps;
        return RepositoryProvider.Other;
    }

    private static string NameFromUrl(string u)
    {
        var last = u.TrimEnd('/').Split('/', ':').Last().RemoveSuffix(".git");
        return last.Length == 0 ? "repositório" : last;
    }
}

internal static class StringExtensions
{
    public static string RemoveSuffix(this string s, string suffix)
        => s.EndsWith(suffix, StringComparison.OrdinalIgnoreCase) ? s[..^suffix.Length] : s;
}
