using Kronyx.Domain.Common;

namespace Kronyx.Domain.SourceControl;

public enum ScmProvider { GitHub, GitLab, Bitbucket, AzureDevOps, Gitea, Other }

public static class ScmProviders
{
    /// <summary>Servidores próprios (Gitea, Git genérico) não têm endereço padrão: o endereço é obrigatório.</summary>
    public static bool RequiresBaseUrl(ScmProvider p) => p is ScmProvider.Gitea or ScmProvider.Other;
    /// <summary>O Bitbucket autentica com usuário + senha de aplicativo.</summary>
    public static bool RequiresUsername(ScmProvider p) => p == ScmProvider.Bitbucket;
    /// <summary>No Azure DevOps a organização faz parte do endereço da API.</summary>
    public static bool RequiresOrganization(ScmProvider p) => p == ScmProvider.AzureDevOps;
}

public record ScmConnectionData(string Name, ScmProvider Provider, string? BaseUrl, string? Username, string? Organization, string? Token, bool Active);

/// <summary>Conexão com um serviço de código-fonte (GitHub, GitLab…), usada pelo sistema para acessar os repositórios.</summary>
public class ScmConnection : Entity
{
    public const int MaxNameLength = 100;

    public string Name { get; private set; } = string.Empty;
    public ScmProvider Provider { get; private set; }
    public string? BaseUrl { get; private set; }
    public string? Username { get; private set; }
    /// <summary>Organização, grupo ou workspace (opcional; obrigatório no Azure DevOps).</summary>
    public string? Organization { get; private set; }
    /// <summary>Token cifrado (nunca guardado em texto puro).</summary>
    public string? EncryptedToken { get; private set; }
    /// <summary>Final do token, só para o usuário reconhecer qual está cadastrado.</summary>
    public string? TokenHint { get; private set; }
    public bool Active { get; private set; } = true;
    public DateTime CreatedAt { get; private set; } = DateTime.UtcNow;
    public DateTime UpdatedAt { get; private set; } = DateTime.UtcNow;

    private ScmConnection() { }

    /// <param name="protect">Cifra o token recebido; só é chamado quando há token novo.</param>
    public static ScmConnection Create(ScmConnectionData data, Func<string, string> protect)
    {
        var connection = new ScmConnection();
        connection.Apply(data, protect, isNew: true);
        return connection;
    }

    /// <summary>Token em branco numa atualização mantém o atual.</summary>
    public void Update(ScmConnectionData data, Func<string, string> protect) => Apply(data, protect, isNew: false);

    private void Apply(ScmConnectionData data, Func<string, string> protect, bool isNew)
    {
        var name = (data.Name ?? string.Empty).Trim();
        if (name.Length == 0) throw new DomainException("O nome da conexão é obrigatório.");
        if (name.Length > MaxNameLength) throw new DomainException($"O nome deve ter no máximo {MaxNameLength} caracteres.");
        if (!Enum.IsDefined(data.Provider)) throw new DomainException("Provedor de repositório inválido.");

        var baseUrl = (data.BaseUrl ?? string.Empty).Trim();
        if (baseUrl.Length == 0 && ScmProviders.RequiresBaseUrl(data.Provider)) throw new DomainException("Informe o endereço do servidor.");
        if (baseUrl.Length > 500) throw new DomainException("O endereço deve ter no máximo 500 caracteres.");
        if (baseUrl.Length > 0 && !(Uri.TryCreate(baseUrl, UriKind.Absolute, out var uri) && uri.Scheme is "http" or "https"))
            throw new DomainException("O endereço deve ser uma URL válida (http:// ou https://).");

        var username = (data.Username ?? string.Empty).Trim();
        if (username.Length == 0 && ScmProviders.RequiresUsername(data.Provider)) throw new DomainException("Informe o usuário.");
        if (username.Length > 100) throw new DomainException("O usuário deve ter no máximo 100 caracteres.");

        var organization = (data.Organization ?? string.Empty).Trim();
        if (organization.Length == 0 && ScmProviders.RequiresOrganization(data.Provider)) throw new DomainException("Informe a organização do Azure DevOps.");
        if (organization.Length > 100) throw new DomainException("A organização deve ter no máximo 100 caracteres.");

        var token = data.Token?.Trim();
        var hasNewToken = !string.IsNullOrEmpty(token);
        if (!hasNewToken && (isNew || EncryptedToken is null || data.Provider != Provider))
            throw new DomainException("Informe o token de acesso.");
        if (token?.Length > 1000) throw new DomainException("O token deve ter no máximo 1000 caracteres.");

        Name = name;
        Provider = data.Provider;
        BaseUrl = baseUrl.Length == 0 ? null : baseUrl.TrimEnd('/');
        Username = username.Length == 0 ? null : username;
        Organization = organization.Length == 0 ? null : organization;
        if (hasNewToken)
        {
            EncryptedToken = protect(token!);
            TokenHint = token!.Length > 4 ? "…" + token[^4..] : "••••";
        }
        Active = data.Active;
        UpdatedAt = DateTime.UtcNow;
    }
}
