namespace Kronyx.Domain.SourceControl;

/// <summary>Endereço de um repositório decomposto em servidor e caminho, aceitando https://, ssh:// e o formato scp (git@host:caminho).</summary>
/// <param name="Port">Porta explícita, só em endereços http(s): é parte da identidade do servidor (ex.: localhost:3000).</param>
/// <param name="IsHttp">Em ssh a porta é outra e não identifica o servidor web.</param>
public record RepoLocation(string Host, IReadOnlyList<string> Segments, int? Port = null, bool IsHttp = false)
{
    public static RepoLocation? Parse(string? url)
    {
        var u = (url ?? string.Empty).Trim();
        if (u.Length == 0) return null;

        string host, path;
        int? port = null;
        var http = false;
        if (Uri.TryCreate(u, UriKind.Absolute, out var uri) && uri.Scheme is "http" or "https" or "ssh" or "git" && !string.IsNullOrEmpty(uri.Host))
        {
            host = uri.Host;
            path = uri.AbsolutePath;
            http = uri.Scheme is "http" or "https";
            if (http && !uri.IsDefaultPort) port = uri.Port;
        }
        else
        {
            var at = u.IndexOf('@');
            var colon = u.IndexOf(':');
            if (at < 0 || colon <= at + 1) return null;
            host = u[(at + 1)..colon];
            path = u[(colon + 1)..];
        }

        var segments = path.Split('/', StringSplitOptions.RemoveEmptyEntries).Select(Uri.UnescapeDataString).ToList();
        if (segments.Count == 0) return null;
        var last = segments[^1];
        if (last.EndsWith(".git", StringComparison.OrdinalIgnoreCase)) segments[^1] = last[..^4];
        return new RepoLocation(host.ToLowerInvariant(), segments, port, http);
    }

    /// <summary>Caminho completo (grupo/subgrupo/repositório).</summary>
    public string Path => string.Join('/', Segments);
}
