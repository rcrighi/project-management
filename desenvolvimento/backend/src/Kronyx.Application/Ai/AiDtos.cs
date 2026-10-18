using Kronyx.Domain.Ai;

namespace Kronyx.Application.Ai;

public record AiAccountRequest(string Name, AiProvider Provider, string? Model, string? BaseUrl, string? ApiKey, bool Active, bool IsDefault, AiAuthMode AuthMode = AiAuthMode.ApiKey);

/// <summary>A chave nunca é devolvida: só se existe e o final dela.</summary>
public record AiAccountResponse(Guid Id, string Name, AiProvider Provider, AiAuthMode AuthMode, bool IsLocal, string? Model, string? BaseUrl, bool HasApiKey, string? ApiKeyHint, bool Active, bool IsDefault, DateTime UpdatedAt)
{
    public static AiAccountResponse From(AiAccount a) => new(
        a.Id, a.Name, a.Provider, a.AuthMode, AiProviders.IsLocal(a.Provider), a.Model, a.BaseUrl, a.EncryptedApiKey is not null, a.ApiKeyHint, a.Active, a.IsDefault, a.UpdatedAt);
}

/// <summary>Se o CLI de um provedor está instalado no servidor da API (e em que versão).</summary>
public record AiCliStatus(AiProvider Provider, string Command, bool Installed, string? Version, bool LoggedIn, string? Account);

/// <summary>Modelos que a conta pode usar. <c>Source</c>: "provider" (consultado agora), "cli" (sugestões do CLI da assinatura) ou "fallback" (consulta falhou).</summary>
public record AiModelsResponse(IReadOnlyList<string> Models, string? DefaultModel, string Source, string? Message);

public record AiTestResult(bool Ok, string Message, int LatencyMs, IReadOnlyList<string> Models);
