using Kronyx.Domain.Common;

namespace Kronyx.Domain.Checklists;

public enum ChecklistStatus { Todo, Doing, Done }

/// <summary>Sub-tarefa em formato de checklist dentro de uma tarefa, com o registro de quando foi iniciada e concluída.</summary>
public class ChecklistItem : Entity
{
    public const int MaxTitleLength = 200;
    public const int MaxItemsPerTask = 100;

    public Guid ProjectId { get; private set; }
    public Guid TaskId { get; private set; }
    public string Title { get; private set; } = string.Empty;
    public ChecklistStatus Status { get; private set; } = ChecklistStatus.Todo;
    public int Position { get; private set; }
    public DateTime CreatedAt { get; private set; } = DateTime.UtcNow;
    public string CreatedBy { get; private set; } = string.Empty;
    public DateTime? StartedAt { get; private set; }
    public DateTime? CompletedAt { get; private set; }

    private ChecklistItem() { }

    public static ChecklistItem Create(Guid projectId, Guid taskId, string title, int position, string createdBy, DateTime now)
        => new() { ProjectId = projectId, TaskId = taskId, Title = CleanTitle(title), Position = position, CreatedAt = now, CreatedBy = (createdBy ?? string.Empty).Trim() };

    /// <summary>
    /// Altera o título e/ou o estado. Iniciar grava a hora de início; concluir grava a de conclusão (e o início, se faltava);
    /// reabrir apaga a conclusão; voltar para "a fazer" apaga também o início.
    /// </summary>
    public void Update(string title, ChecklistStatus status, DateTime now)
    {
        if (!Enum.IsDefined(status)) throw new DomainException("Estado inválido.");
        Title = CleanTitle(title);
        if (status == Status) return;
        switch (status)
        {
            case ChecklistStatus.Todo:
                StartedAt = null;
                CompletedAt = null;
                break;
            case ChecklistStatus.Doing:
                StartedAt ??= now;
                CompletedAt = null;
                break;
            case ChecklistStatus.Done:
                StartedAt ??= now;
                CompletedAt = now;
                break;
        }
        Status = status;
    }

    private static string CleanTitle(string? title)
    {
        var text = (title ?? string.Empty).Trim();
        if (text.Length == 0) throw new DomainException("Informe o título da sub-tarefa.");
        if (text.Length > MaxTitleLength) throw new DomainException($"O título da sub-tarefa deve ter no máximo {MaxTitleLength} caracteres.");
        return text;
    }
}
