using Kronyx.Domain.Attachments;

namespace Kronyx.Application.Attachments;

/// <summary>
/// Mantém o disco em dia com o banco: os anexos saem do banco em cascata quando o projeto ou a tarefa é excluído,
/// mas os arquivos não. Quem exclui coleta os ids antes, grava no banco e só então manda apagar os arquivos.
/// </summary>
public class AttachmentCleaner(IAttachmentRepository attachments, IAttachmentStorage storage, TimeProvider clock)
{
    /// <summary>Folga para não apagar um arquivo que acabou de ser gravado e ainda não teve o anexo salvo no banco.</summary>
    public static readonly TimeSpan OrphanGrace = TimeSpan.FromHours(1);

    public Task<IReadOnlyList<Guid>> OfProjectAsync(Guid projectId, CancellationToken ct = default) => attachments.ListIdsByProjectAsync(projectId, ct);

    public Task<IReadOnlyList<Guid>> OfTasksAsync(Guid projectId, IReadOnlyCollection<Guid> taskIds, CancellationToken ct = default) => attachments.ListIdsByTasksAsync(projectId, taskIds, ct);

    /// <summary>Apaga os arquivos (chame depois de gravar a exclusão no banco). Falhar aqui não deve desfazer a exclusão: a varredura recolhe o que sobrar.</summary>
    public void Discard(IEnumerable<Guid> ids)
    {
        foreach (var id in ids)
        {
            try { storage.Delete(id); }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException) { /* sobra um órfão; a varredura apaga depois */ }
        }
    }

    /// <summary>Apaga os arquivos que não pertencem mais a nenhum anexo (ex.: sobras de exclusões antigas ou de falhas). Devolve quantos apagou.</summary>
    public async Task<int> PurgeOrphansAsync(CancellationToken ct = default)
    {
        var known = (await attachments.ListAllIdsAsync(ct)).ToHashSet();
        var limit = clock.GetUtcNow().UtcDateTime - OrphanGrace;
        var orphans = storage.List().Where(f => !known.Contains(f.Id) && f.LastWriteUtc < limit).Select(f => f.Id).ToList();
        Discard(orphans);
        return orphans.Count;
    }
}
