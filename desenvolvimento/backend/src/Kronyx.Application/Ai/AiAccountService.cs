using Kronyx.Application.Common;
using Kronyx.Domain.Ai;

namespace Kronyx.Application.Ai;

public interface IAiAccountService
{
    Task<IReadOnlyList<AiAccountResponse>> ListAsync(CancellationToken ct = default);
    Task<AiAccountResponse> CreateAsync(AiAccountRequest request, CancellationToken ct = default);
    Task<AiAccountResponse> UpdateAsync(Guid id, AiAccountRequest request, CancellationToken ct = default);
    Task DeleteAsync(Guid id, CancellationToken ct = default);
    Task<AiTestResult> TestAsync(Guid id, CancellationToken ct = default);
    Task<IReadOnlyList<AiCliStatus>> CliStatusAsync(CancellationToken ct = default);
    Task<AiModelsResponse> ModelsAsync(Guid id, CancellationToken ct = default);
}

public class AiAccountService(IAiAccountRepository accounts, ISecretProtector secrets, IAiConnectionTester tester) : IAiAccountService
{
    public async Task<IReadOnlyList<AiAccountResponse>> ListAsync(CancellationToken ct = default)
        => (await accounts.ListAsync(ct)).Select(AiAccountResponse.From).ToList();

    public async Task<AiAccountResponse> CreateAsync(AiAccountRequest r, CancellationToken ct = default)
    {
        var existing = await accounts.ListAsync(ct);
        // A primeira conta ativa vira a padrão automaticamente.
        var makeDefault = r.IsDefault || (r.Active && !existing.Any(a => a.IsDefault && a.Active));
        var account = AiAccount.Create(ToData(r, makeDefault), secrets.Protect);
        if (account.IsDefault) UnsetOthers(existing, account.Id);
        await accounts.AddAsync(account, ct);
        await accounts.SaveChangesAsync(ct);
        return AiAccountResponse.From(account);
    }

    public async Task<AiAccountResponse> UpdateAsync(Guid id, AiAccountRequest r, CancellationToken ct = default)
    {
        var account = await FindAsync(id, ct);
        account.Update(ToData(r, r.IsDefault), secrets.Protect);
        if (account.IsDefault) UnsetOthers(await accounts.ListAsync(ct), id);
        await accounts.SaveChangesAsync(ct);
        return AiAccountResponse.From(account);
    }

    public async Task DeleteAsync(Guid id, CancellationToken ct = default)
    {
        var account = await FindAsync(id, ct);
        accounts.Remove(account);
        await accounts.SaveChangesAsync(ct);
    }

    public async Task<AiTestResult> TestAsync(Guid id, CancellationToken ct = default)
    {
        var account = await FindAsync(id, ct);
        var key = account.EncryptedApiKey is null ? null : secrets.Unprotect(account.EncryptedApiKey);
        return await tester.TestAsync(account.Provider, account.AuthMode, account.BaseUrl, key, ct);
    }

    /// <summary>Sugestões para contas de assinatura: os CLIs não listam modelos, então oferecemos os mais usados (o usuário pode digitar outro).</summary>
    private static readonly Dictionary<AiProvider, string[]> CliModels = new()
    {
        [AiProvider.Anthropic] = ["claude-fable-5-1", "claude-opus-5-5", "claude-sonnet-5-5", "claude-haiku-5-5"],
        [AiProvider.OpenAI] = ["gpt-5", "gpt-5-codex"],
        [AiProvider.Gemini] = ["gemini-2.5-pro", "gemini-2.5-flash"],
    };

    public async Task<AiModelsResponse> ModelsAsync(Guid id, CancellationToken ct = default)
    {
        var account = await FindAsync(id, ct);
        if (account.AuthMode == AiAuthMode.Subscription)
            return new(WithDefault(CliModels.GetValueOrDefault(account.Provider, []), account.Model), account.Model, "cli", null);

        var key = account.EncryptedApiKey is null ? null : secrets.Unprotect(account.EncryptedApiKey);
        var result = await tester.TestAsync(account.Provider, account.AuthMode, account.BaseUrl, key, ct);
        return result.Ok
            ? new(WithDefault(result.Models.OrderBy(m => m, StringComparer.OrdinalIgnoreCase).ToList(), account.Model), account.Model, "provider", null)
            : new(WithDefault([], account.Model), account.Model, "fallback", result.Message);
    }

    private static IReadOnlyList<string> WithDefault(IEnumerable<string> models, string? def)
        => def is { Length: > 0 } && !models.Contains(def) ? [def, .. models] : models.ToList();

    public Task<IReadOnlyList<AiCliStatus>> CliStatusAsync(CancellationToken ct = default) => tester.CliStatusAsync(ct);

    private static AiAccountData ToData(AiAccountRequest r, bool isDefault) => new(r.Name, r.Provider, r.Model, r.BaseUrl, r.ApiKey, r.Active, isDefault, r.AuthMode);

    private static void UnsetOthers(IEnumerable<AiAccount> all, Guid keep)
    {
        foreach (var a in all.Where(a => a.Id != keep && a.IsDefault)) a.ClearDefault();
    }

    private async Task<AiAccount> FindAsync(Guid id, CancellationToken ct)
        => await accounts.GetAsync(id, ct) ?? throw new NotFoundException("Conta de IA não encontrada.");
}
