using Kronyx.Domain.Common;

namespace Kronyx.Domain.Ai;

public enum AiProvider { OpenAI, Anthropic, Gemini, AzureOpenAI, Mistral, Groq, DeepSeek, Ollama, LmStudio, OpenAiCompatible }

/// <summary>Como o sistema se autentica: com chave de API, ou usando o CLI oficial já logado numa assinatura.</summary>
public enum AiAuthMode { ApiKey, Subscription }

public static class AiProviders
{
    /// <summary>Provedores que têm CLI oficial utilizável com assinatura (Claude Code, Codex, Gemini CLI).</summary>
    public static bool SupportsSubscription(AiProvider p) => p is AiProvider.Anthropic or AiProvider.OpenAI or AiProvider.Gemini;

    /// <summary>IAs executadas na infraestrutura do próprio cliente: não exigem chave, mas exigem endereço.</summary>
    public static bool IsLocal(AiProvider p) => p is AiProvider.Ollama or AiProvider.LmStudio or AiProvider.OpenAiCompatible;
    public static bool RequiresBaseUrl(AiProvider p) => IsLocal(p) || p == AiProvider.AzureOpenAI;
    public static bool RequiresKey(AiProvider p) => !IsLocal(p);
}

public record AiAccountData(string Name, AiProvider Provider, string? Model, string? BaseUrl, string? ApiKey, bool Active, bool IsDefault, AiAuthMode AuthMode = AiAuthMode.ApiKey);

/// <summary>Conta de um provedor de IA (nuvem ou local) usada pelo sistema.</summary>
public class AiAccount : Entity
{
    public const int MaxNameLength = 100;

    public string Name { get; private set; } = string.Empty;
    public AiProvider Provider { get; private set; }
    public AiAuthMode AuthMode { get; private set; } = AiAuthMode.ApiKey;
    public string? Model { get; private set; }
    public string? BaseUrl { get; private set; }
    /// <summary>Chave cifrada (nunca guardada em texto puro).</summary>
    public string? EncryptedApiKey { get; private set; }
    /// <summary>Final da chave, só para o usuário reconhecer qual está cadastrada.</summary>
    public string? ApiKeyHint { get; private set; }
    public bool Active { get; private set; } = true;
    public bool IsDefault { get; private set; }
    public DateTime CreatedAt { get; private set; } = DateTime.UtcNow;
    public DateTime UpdatedAt { get; private set; } = DateTime.UtcNow;

    private AiAccount() { }

    /// <param name="protect">Cifra a chave recebida; só é chamado quando há chave nova.</param>
    public static AiAccount Create(AiAccountData data, Func<string, string> protect)
    {
        var account = new AiAccount();
        account.Apply(data, protect, isNew: true);
        return account;
    }

    /// <summary>Chave em branco numa atualização mantém a atual.</summary>
    public void Update(AiAccountData data, Func<string, string> protect) => Apply(data, protect, isNew: false);

    public void ClearDefault() => IsDefault = false;

    private void Apply(AiAccountData data, Func<string, string> protect, bool isNew)
    {
        var name = (data.Name ?? string.Empty).Trim();
        if (name.Length == 0) throw new DomainException("O nome da conta é obrigatório.");
        if (name.Length > MaxNameLength) throw new DomainException($"O nome deve ter no máximo {MaxNameLength} caracteres.");
        if (!Enum.IsDefined(data.Provider)) throw new DomainException("Provedor de IA inválido.");

        if (!Enum.IsDefined(data.AuthMode)) throw new DomainException("Forma de autenticação inválida.");
        var subscription = data.AuthMode == AiAuthMode.Subscription;
        if (subscription && !AiProviders.SupportsSubscription(data.Provider))
            throw new DomainException("Este provedor não oferece uso por assinatura; use a chave de API.");

        var baseUrl = subscription ? string.Empty : (data.BaseUrl ?? string.Empty).Trim();
        if (!subscription && AiProviders.RequiresBaseUrl(data.Provider) && baseUrl.Length == 0)
            throw new DomainException(AiProviders.IsLocal(data.Provider) ? "Informe o endereço do servidor da IA local." : "Informe o endpoint do recurso Azure.");
        if (baseUrl.Length > 0 && !(Uri.TryCreate(baseUrl, UriKind.Absolute, out var uri) && uri.Scheme is "http" or "https"))
            throw new DomainException("O endereço deve ser uma URL válida (http:// ou https://).");

        var model = (data.Model ?? string.Empty).Trim();
        if (model.Length > 100) throw new DomainException("O modelo deve ter no máximo 100 caracteres.");

        var key = subscription ? null : data.ApiKey?.Trim();
        var hasNewKey = !string.IsNullOrEmpty(key);
        if (!subscription && AiProviders.RequiresKey(data.Provider) && !hasNewKey && (isNew || EncryptedApiKey is null || data.Provider != Provider))
            throw new DomainException("Informe a chave de API.");
        if (data.IsDefault && !data.Active) throw new DomainException("A conta padrão precisa estar ativa.");

        Name = name;
        Provider = data.Provider;
        AuthMode = data.AuthMode;
        Model = model.Length == 0 ? null : model;
        BaseUrl = baseUrl.Length == 0 ? null : baseUrl.TrimEnd('/');
        if (hasNewKey)
        {
            EncryptedApiKey = protect(key!);
            ApiKeyHint = key!.Length > 4 ? "…" + key[^4..] : "••••";
        }
        else if (subscription || (AiProviders.IsLocal(data.Provider) && isNew))
        {
            EncryptedApiKey = null;
            ApiKeyHint = null;
        }
        Active = data.Active;
        IsDefault = data.IsDefault;
        UpdatedAt = DateTime.UtcNow;
    }
}
