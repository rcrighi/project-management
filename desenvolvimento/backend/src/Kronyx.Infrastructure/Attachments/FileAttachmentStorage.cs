using Kronyx.Domain.Attachments;
using Kronyx.Domain.Common;

namespace Kronyx.Infrastructure.Attachments;

/// <summary>Guarda cada anexo como um arquivo <c>{id}.bin</c> numa pasta (volume persistente no Docker).</summary>
public class FileAttachmentStorage(string root) : IAttachmentStorage
{
    private string PathOf(Guid id) => Path.Combine(root, $"{id:N}.bin");

    public async Task<long> SaveAsync(Guid id, Stream content, long maxBytes, CancellationToken ct = default)
    {
        Directory.CreateDirectory(root);
        var path = PathOf(id);
        long written = 0;
        try
        {
            await using var target = new FileStream(path, FileMode.CreateNew, FileAccess.Write, FileShare.None, 81920, useAsync: true);
            var buffer = new byte[81920];
            int read;
            while ((read = await content.ReadAsync(buffer, ct)) > 0)
            {
                written += read;
                if (written > maxBytes) throw new DomainException($"O arquivo deve ter no máximo {maxBytes / 1024 / 1024} MB.");
                await target.WriteAsync(buffer.AsMemory(0, read), ct);
            }
        }
        catch
        {
            Delete(id);
            throw;
        }
        return written;
    }

    public IReadOnlyList<StoredAttachment> List()
    {
        if (!Directory.Exists(root)) return [];
        var found = new List<StoredAttachment>();
        foreach (var path in Directory.EnumerateFiles(root, "*.bin"))
            if (Guid.TryParseExact(Path.GetFileNameWithoutExtension(path), "N", out var id)) found.Add(new StoredAttachment(id, File.GetLastWriteTimeUtc(path)));
        return found;
    }

    public Stream Open(Guid id)
    {
        var path = PathOf(id);
        if (!File.Exists(path)) throw new FileNotFoundException("O arquivo do anexo não foi encontrado no armazenamento.");
        return new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read, 81920, useAsync: true);
    }

    public void Delete(Guid id)
    {
        try { File.Delete(PathOf(id)); }
        catch (IOException) { /* arquivo preso: sobra um órfão, sem afetar o usuário */ }
    }
}
