using Kronyx.Application.Ai;
using Kronyx.Application.Common;
using Kronyx.Domain.Projects;
using Kronyx.Domain.SourceControl;

namespace Kronyx.Application.SourceControl;

/// <summary>Último envio de código ao repositório.</summary>
public record ScmLastPush(DateTime At, string Author, string Branch, string? Message, string? Sha);

/// <summary>Falha ao consultar o serviço (token recusado, repositório inexistente, fora do ar…), com texto para o usuário.</summary>
public class ScmActivityException(string message) : Exception(message);

/// <summary>Consulta, na API do serviço, quem enviou código por último e para qual branch.</summary>
public interface IScmActivityClient
{
    /// <returns>Nulo quando o repositório ainda não tem nenhum envio.</returns>
    Task<ScmLastPush?> GetLastPushAsync(ScmConnectionAccess access, RepoLocation repo, string? branch, CancellationToken ct = default);
}

/// <summary>Dados para falar com o serviço, já com o token decifrado.</summary>
public record ScmConnectionAccess(ScmProvider Provider, string? BaseUrl, string? Username, string? Organization, string Token);

public enum RepositoryActivityStatus { Ok, Empty, NoConnection, Unsupported, Error }

public record RepositoryActivityResponse(string Name, string Url, string Branch, ScmProvider? Provider, RepositoryActivityStatus Status, string? Message, string? ConnectionName, ScmLastPush? LastPush);

public interface IRepositoryActivityService
{
    Task<IReadOnlyList<RepositoryActivityResponse>> GetForProjectAsync(Guid projectId, CancellationToken ct = default);
}

public class RepositoryActivityService(IProjectRepository projects, IScmConnectionRepository connections, ISecretProtector secrets, IScmActivityClient client) : IRepositoryActivityService
{
    public async Task<IReadOnlyList<RepositoryActivityResponse>> GetForProjectAsync(Guid projectId, CancellationToken ct = default)
    {
        var project = await projects.GetByIdAsync(projectId, ct) ?? throw new NotFoundException("Projeto não encontrado.");
        if (project.Repositories.Count == 0) return [];
        var available = (await connections.ListAsync(ct)).Where(c => c.Active && c.EncryptedToken is not null).ToList();
        return await Task.WhenAll(project.Repositories.Select(r => ForRepositoryAsync(r, available, ct)));
    }

    private async Task<RepositoryActivityResponse> ForRepositoryAsync(CodeRepository repo, IReadOnlyList<ScmConnection> available, CancellationToken ct)
    {
        RepositoryActivityResponse Result(RepositoryActivityStatus status, string? message, ScmConnection? c = null, ScmLastPush? push = null)
            => new(repo.Name, repo.Url, repo.Branch, c?.Provider, status, message, c?.Name, push);

        var location = RepoLocation.Parse(repo.Url);
        if (location is null) return Result(RepositoryActivityStatus.Error, "Não foi possível interpretar o endereço do repositório.");

        var connection = ScmHosts.Pick(available, location);
        if (connection is null)
            return Result(RepositoryActivityStatus.NoConnection, $"Nenhuma conexão ativa para {location.Host}. Cadastre-a em Configurações → Repositórios de código.");
        if (connection.Provider == ScmProvider.Other)
            return Result(RepositoryActivityStatus.Unsupported, "Este tipo de servidor não permite consultar a atividade do repositório.", connection);

        try
        {
            var access = new ScmConnectionAccess(connection.Provider, connection.BaseUrl, connection.Username, connection.Organization, secrets.Unprotect(connection.EncryptedToken!));
            var push = await client.GetLastPushAsync(access, location, string.IsNullOrWhiteSpace(repo.Branch) ? null : repo.Branch, ct);
            return push is null
                ? Result(RepositoryActivityStatus.Empty, "O repositório ainda não recebeu nenhum envio de código.", connection)
                : Result(RepositoryActivityStatus.Ok, null, connection, push);
        }
        catch (ScmActivityException e)
        {
            return Result(RepositoryActivityStatus.Error, e.Message, connection);
        }
    }
}
