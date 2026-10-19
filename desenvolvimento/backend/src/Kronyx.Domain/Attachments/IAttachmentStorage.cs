namespace Kronyx.Domain.Attachments;

public record StoredAttachment(Guid Id, DateTime LastWriteUtc);

/// <summary>Onde ficam os bytes dos anexos (fora do banco, para suportar arquivos grandes). A chave é o id do anexo.</summary>
public interface IAttachmentStorage
{
    /// <summary>Grava o conteúdo e devolve quantos bytes foram gravados; interrompe e apaga se passar de <paramref name="maxBytes"/>.</summary>
    Task<long> SaveAsync(Guid id, Stream content, long maxBytes, CancellationToken ct = default);
    Stream Open(Guid id);
    void Delete(Guid id);
    /// <summary>Arquivos guardados, com a data da última gravação (para achar os que perderam o anexo).</summary>
    IReadOnlyList<StoredAttachment> List();
}
