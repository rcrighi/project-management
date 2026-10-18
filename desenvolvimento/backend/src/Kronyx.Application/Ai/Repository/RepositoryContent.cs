using Kronyx.Application.SourceControl;
using Kronyx.Domain.SourceControl;

namespace Kronyx.Application.Ai.Repository;

public record RepoOverview(
    string? Description, string? DefaultBranch, IReadOnlyDictionary<string, long> Languages, long? SizeKb, bool Archived,
    DateTime? CreatedAt, DateTime? PushedAt, string? License, IReadOnlyList<string> Topics, int? OpenIssues);

/// <summary>Arquivo do repositório. <c>Size</c> é nulo nos serviços que não informam o tamanho na listagem.</summary>
public record RepoFile(string Path, long? Size);

public record RepoTree(IReadOnlyList<RepoFile> Files, bool Truncated);

public record RepoCommit(string Sha, string Author, DateTime Date, string Message);

/// <summary>Lê estrutura, arquivos e histórico de um repositório na API do serviço de código-fonte.</summary>
public interface IScmContentClient
{
    Task<RepoOverview> GetOverviewAsync(ScmConnectionAccess access, RepoLocation repo, CancellationToken ct = default);
    Task<RepoTree> GetTreeAsync(ScmConnectionAccess access, RepoLocation repo, string branch, CancellationToken ct = default);
    /// <returns>Texto do arquivo (cortado em <paramref name="maxChars"/>); nulo se o arquivo não existir ou não for texto.</returns>
    Task<string?> GetFileAsync(ScmConnectionAccess access, RepoLocation repo, string branch, string path, int maxChars, CancellationToken ct = default);
    Task<IReadOnlyList<RepoCommit>> GetCommitsAsync(ScmConnectionAccess access, RepoLocation repo, string branch, int take, CancellationToken ct = default);
}
