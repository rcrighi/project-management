using Kronyx.Domain.Common;

namespace Kronyx.Domain.Attachments;

/// <summary>Classificação do arquivo anexado à tarefa.</summary>
public enum AttachmentKind { Document, Specification, Evidence, Contract, Minutes, Report, Image, Other }

/// <summary>Dados do anexo sem o conteúdo do arquivo (usado nas listagens, para não carregar os bytes).</summary>
public record AttachmentSummary(Guid Id, Guid ProjectId, Guid TaskId, AttachmentKind Kind, string FileName, string ContentType, long SizeBytes, string Description, DateTime CreatedAt, string CreatedBy);

/// <summary>Arquivo anexado a uma tarefa, com classificação, descrição, data e quem anexou. Os bytes ficam no <see cref="IAttachmentStorage"/>, com o <see cref="Entity.Id"/> como chave.</summary>
public class TaskAttachment : Entity
{
    public const long MaxFileBytes = 150L * 1024 * 1024;
    public const int MaxFileNameLength = 255;
    public const int MaxDescriptionLength = 500;

    public Guid ProjectId { get; private set; }
    public Guid TaskId { get; private set; }
    public AttachmentKind Kind { get; private set; }
    public string FileName { get; private set; } = string.Empty;
    public string ContentType { get; private set; } = "application/octet-stream";
    public long SizeBytes { get; private set; }
    public string Description { get; private set; } = string.Empty;
    public DateTime CreatedAt { get; private set; } = DateTime.UtcNow;
    public string CreatedBy { get; private set; } = string.Empty;

    private TaskAttachment() { }

    public static TaskAttachment Create(Guid projectId, Guid taskId, AttachmentKind kind, string fileName, string? contentType, string? description, long sizeBytes, string createdBy, DateTime now)
    {
        if (!Enum.IsDefined(kind)) throw new DomainException("Tipo de arquivo inválido.");
        var name = Path.GetFileName((fileName ?? string.Empty).Trim().Replace('\\', '/'));
        if (name.Length == 0) throw new DomainException("Informe o nome do arquivo.");
        if (name.Length > MaxFileNameLength) throw new DomainException($"O nome do arquivo deve ter no máximo {MaxFileNameLength} caracteres.");
        if (sizeBytes <= 0) throw new DomainException("O arquivo está vazio.");
        if (sizeBytes > MaxFileBytes) throw new DomainException($"O arquivo deve ter no máximo {MaxFileBytes / 1024 / 1024} MB.");
        var text = (description ?? string.Empty).Trim();
        if (text.Length > MaxDescriptionLength) throw new DomainException($"A descrição deve ter no máximo {MaxDescriptionLength} caracteres.");
        var type = string.IsNullOrWhiteSpace(contentType) ? "application/octet-stream" : contentType.Trim();
        return new TaskAttachment
        {
            ProjectId = projectId, TaskId = taskId, Kind = kind, FileName = name, ContentType = type.Length > 150 ? "application/octet-stream" : type,
            SizeBytes = sizeBytes, Description = text, CreatedAt = now, CreatedBy = (createdBy ?? string.Empty).Trim(),
        };
    }

    /// <summary>Só a classificação e a descrição podem ser corrigidas; o arquivo em si não muda.</summary>
    public void Describe(AttachmentKind kind, string? description)
    {
        if (!Enum.IsDefined(kind)) throw new DomainException("Tipo de arquivo inválido.");
        var text = (description ?? string.Empty).Trim();
        if (text.Length > MaxDescriptionLength) throw new DomainException($"A descrição deve ter no máximo {MaxDescriptionLength} caracteres.");
        Kind = kind;
        Description = text;
    }
}
