namespace Kronyx.Domain.SourceControl;

public static class ScmHosts
{
    /// <summary>Servidor público de cada serviço (vazio nos que só existem em servidores próprios).</summary>
    public static string? DefaultHost(ScmProvider p) => p switch
    {
        ScmProvider.GitHub => "github.com",
        ScmProvider.GitLab => "gitlab.com",
        ScmProvider.Bitbucket => "bitbucket.org",
        ScmProvider.AzureDevOps => "dev.azure.com",
        _ => null,
    };

    public static bool IsAzureHost(string host)
        => host is "dev.azure.com" or "ssh.dev.azure.com" || host.EndsWith(".visualstudio.com", StringComparison.OrdinalIgnoreCase);

    /// <summary>Servidor ao qual a conexão se refere: o endereço informado ou, na falta dele, o público do serviço.</summary>
    public static string? HostOf(ScmConnection c)
    {
        if (!string.IsNullOrWhiteSpace(c.BaseUrl) && Uri.TryCreate(c.BaseUrl, UriKind.Absolute, out var uri)) return uri.Host.ToLowerInvariant();
        return DefaultHost(c.Provider);
    }

    /// <summary>A conexão atende o repositório quando os servidores coincidem (no Azure DevOps, qualquer endereço da Microsoft).</summary>
    public static bool Serves(ScmConnection c, RepoLocation repo)
    {
        var host = HostOf(c);
        if (host is null) return false;
        if (c.Provider == ScmProvider.AzureDevOps && IsAzureHost(repo.Host) && IsAzureHost(host)) return true;
        if (!string.Equals(host, repo.Host, StringComparison.OrdinalIgnoreCase)) return false;
        return !repo.IsHttp || PortOf(c) == repo.Port;
    }

    private static int? PortOf(ScmConnection c)
        => !string.IsNullOrWhiteSpace(c.BaseUrl) && Uri.TryCreate(c.BaseUrl, UriKind.Absolute, out var uri) && !uri.IsDefaultPort ? uri.Port : null;

    /// <summary>Entre as conexões que atendem o servidor, prefere a da mesma organização/grupo do repositório.</summary>
    public static ScmConnection? Pick(IEnumerable<ScmConnection> available, RepoLocation location)
    {
        var serving = available.Where(c => Serves(c, location)).ToList();
        var owner = location.Segments[0];
        return serving.FirstOrDefault(c => string.Equals(c.Organization, owner, StringComparison.OrdinalIgnoreCase))
            ?? serving.FirstOrDefault(c => string.IsNullOrEmpty(c.Organization))
            ?? serving.FirstOrDefault();
    }
}
