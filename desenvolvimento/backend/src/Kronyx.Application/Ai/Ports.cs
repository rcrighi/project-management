using Kronyx.Domain.Ai;

namespace Kronyx.Application.Ai;

/// <summary>Cifra e decifra segredos (chaves de API) guardados no banco.</summary>
public interface ISecretProtector
{
    string Protect(string plain);
    string Unprotect(string protectedValue);
}

public enum AiLoginState { Starting, WaitingBrowser, Verifying, Completed, Failed, Cancelled }

/// <summary>Andamento de um login de assinatura conduzido pela interface.</summary>
public record AiLoginStatus(Guid Id, AiProvider Provider, AiLoginState State, string? Url, string? DeviceCode, bool NeedsCode, string? Message);

/// <summary>Conduz o login do CLI oficial (navegador → código) para que o usuário conecte a assinatura sem usar o terminal.</summary>
public interface IAiCliLogin
{
    AiLoginStatus Start(AiProvider provider);
    AiLoginStatus? Get(Guid id);
    Task<AiLoginStatus> SubmitCodeAsync(Guid id, string code);
    void Cancel(Guid id);
    Task LogoutAsync(AiProvider provider, CancellationToken ct = default);
}

/// <summary>Verifica se a conta consegue falar com o provedor (lista os modelos disponíveis).</summary>
public interface IAiConnectionTester
{
    Task<IReadOnlyList<AiCliStatus>> CliStatusAsync(CancellationToken ct = default);
    Task<AiTestResult> TestAsync(AiProvider provider, AiAuthMode authMode, string? baseUrl, string? apiKey, CancellationToken ct = default);
}
