using Kronyx.Domain.SourceControl;

namespace Kronyx.Application.SourceControl;

public record ScmConnectionRequest(string Name, ScmProvider Provider, string? BaseUrl, string? Username, string? Organization, string? Token, bool Active);

/// <summary>O token nunca é devolvido: só se existe e o final dele.</summary>
public record ScmConnectionResponse(Guid Id, string Name, ScmProvider Provider, string? BaseUrl, string? Username, string? Organization, bool HasToken, string? TokenHint, bool Active, DateTime UpdatedAt)
{
    public static ScmConnectionResponse From(ScmConnection c) => new(c.Id, c.Name, c.Provider, c.BaseUrl, c.Username, c.Organization, c.EncryptedToken is not null, c.TokenHint, c.Active, c.UpdatedAt);
}

/// <summary><c>Account</c>: usuário ao qual o token pertence, quando o serviço informa.</summary>
public record ScmTestResult(bool Ok, string Message, int LatencyMs, string? Account);
