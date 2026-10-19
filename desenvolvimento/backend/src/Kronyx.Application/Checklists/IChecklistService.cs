namespace Kronyx.Application.Checklists;

/// <summary>Toda operação devolve o checklist atualizado da tarefa, na ordem de exibição.</summary>
public interface IChecklistService
{
    Task<IReadOnlyList<ChecklistItemResponse>> ListAsync(Guid projectId, Guid taskId, CancellationToken ct = default);
    Task<IReadOnlyList<ChecklistItemResponse>> AddAsync(Guid projectId, Guid taskId, ChecklistItemRequest request, CancellationToken ct = default);
    Task<IReadOnlyList<ChecklistItemResponse>> UpdateAsync(Guid projectId, Guid itemId, ChecklistItemRequest request, CancellationToken ct = default);
    Task<IReadOnlyList<ChecklistItemResponse>> DeleteAsync(Guid projectId, Guid itemId, CancellationToken ct = default);
}
