namespace Kronyx.Domain.Checklists;

public interface IChecklistRepository
{
    /// <summary>Itens da tarefa na ordem do checklist.</summary>
    Task<IReadOnlyList<ChecklistItem>> ListByTaskAsync(Guid projectId, Guid taskId, CancellationToken ct = default);
    Task<ChecklistItem?> GetAsync(Guid projectId, Guid itemId, CancellationToken ct = default);
    Task AddAsync(ChecklistItem item, CancellationToken ct = default);
    void Remove(ChecklistItem item);
    Task SaveChangesAsync(CancellationToken ct = default);
}
