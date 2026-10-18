using Kronyx.Application.Ai;
using Kronyx.Application.Common;
using Kronyx.Domain.SourceControl;

namespace Kronyx.Application.SourceControl;

/// <summary>Verifica se o token consegue falar com o serviço de código-fonte.</summary>
public interface IScmConnectionTester
{
    Task<ScmTestResult> TestAsync(ScmProvider provider, string? baseUrl, string? username, string? organization, string token, CancellationToken ct = default);
}

public interface IScmConnectionService
{
    Task<IReadOnlyList<ScmConnectionResponse>> ListAsync(CancellationToken ct = default);
    Task<ScmConnectionResponse> CreateAsync(ScmConnectionRequest request, CancellationToken ct = default);
    Task<ScmConnectionResponse> UpdateAsync(Guid id, ScmConnectionRequest request, CancellationToken ct = default);
    Task DeleteAsync(Guid id, CancellationToken ct = default);
    Task<ScmTestResult> TestAsync(Guid id, CancellationToken ct = default);
}

public class ScmConnectionService(IScmConnectionRepository connections, ISecretProtector secrets, IScmConnectionTester tester) : IScmConnectionService
{
    public async Task<IReadOnlyList<ScmConnectionResponse>> ListAsync(CancellationToken ct = default)
        => (await connections.ListAsync(ct)).Select(ScmConnectionResponse.From).ToList();

    public async Task<ScmConnectionResponse> CreateAsync(ScmConnectionRequest r, CancellationToken ct = default)
    {
        var connection = ScmConnection.Create(ToData(r), secrets.Protect);
        await connections.AddAsync(connection, ct);
        await connections.SaveChangesAsync(ct);
        return ScmConnectionResponse.From(connection);
    }

    public async Task<ScmConnectionResponse> UpdateAsync(Guid id, ScmConnectionRequest r, CancellationToken ct = default)
    {
        var connection = await FindAsync(id, ct);
        connection.Update(ToData(r), secrets.Protect);
        await connections.SaveChangesAsync(ct);
        return ScmConnectionResponse.From(connection);
    }

    public async Task DeleteAsync(Guid id, CancellationToken ct = default)
    {
        connections.Remove(await FindAsync(id, ct));
        await connections.SaveChangesAsync(ct);
    }

    public async Task<ScmTestResult> TestAsync(Guid id, CancellationToken ct = default)
    {
        var c = await FindAsync(id, ct);
        if (c.EncryptedToken is null) return new(false, "Nenhum token cadastrado.", 0, null);
        return await tester.TestAsync(c.Provider, c.BaseUrl, c.Username, c.Organization, secrets.Unprotect(c.EncryptedToken), ct);
    }

    private static ScmConnectionData ToData(ScmConnectionRequest r) => new(r.Name, r.Provider, r.BaseUrl, r.Username, r.Organization, r.Token, r.Active);

    private async Task<ScmConnection> FindAsync(Guid id, CancellationToken ct)
        => await connections.GetAsync(id, ct) ?? throw new NotFoundException("Conexão de repositório não encontrada.");
}
