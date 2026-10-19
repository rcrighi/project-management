using Kronyx.Application.Common;
using Kronyx.Domain.Checklists;
using Kronyx.Domain.Common;
using Kronyx.Domain.Schedules;

namespace Kronyx.Application.Checklists;

public class ChecklistService(IChecklistRepository items, IScheduleRepository schedules, ICurrentUser user, TimeProvider clock) : IChecklistService
{
    public async Task<IReadOnlyList<ChecklistItemResponse>> ListAsync(Guid projectId, Guid taskId, CancellationToken ct = default)
    {
        await EnsureTaskAsync(projectId, taskId, ct);
        return await ListOfTaskAsync(projectId, taskId, ct);
    }

    public async Task<IReadOnlyList<ChecklistItemResponse>> AddAsync(Guid projectId, Guid taskId, ChecklistItemRequest request, CancellationToken ct = default)
    {
        await EnsureTaskAsync(projectId, taskId, ct);
        var current = await items.ListByTaskAsync(projectId, taskId, ct);
        if (current.Count >= ChecklistItem.MaxItemsPerTask) throw new DomainException($"Uma tarefa pode ter no máximo {ChecklistItem.MaxItemsPerTask} sub-tarefas.");
        var now = clock.GetUtcNow().UtcDateTime;
        var item = ChecklistItem.Create(projectId, taskId, request.Title, current.Count == 0 ? 0 : current.Max(i => i.Position) + 1, user.Login, now);
        item.Update(request.Title, request.Status, now); // permite já criar iniciada ou concluída
        await items.AddAsync(item, ct);
        await items.SaveChangesAsync(ct);
        return await ListOfTaskAsync(projectId, taskId, ct);
    }

    public async Task<IReadOnlyList<ChecklistItemResponse>> UpdateAsync(Guid projectId, Guid itemId, ChecklistItemRequest request, CancellationToken ct = default)
    {
        var item = await FindAsync(projectId, itemId, ct);
        item.Update(request.Title, request.Status, clock.GetUtcNow().UtcDateTime);
        await items.SaveChangesAsync(ct);
        return await ListOfTaskAsync(projectId, item.TaskId, ct);
    }

    public async Task<IReadOnlyList<ChecklistItemResponse>> DeleteAsync(Guid projectId, Guid itemId, CancellationToken ct = default)
    {
        var item = await FindAsync(projectId, itemId, ct);
        items.Remove(item);
        await items.SaveChangesAsync(ct);
        return await ListOfTaskAsync(projectId, item.TaskId, ct);
    }

    private async Task EnsureTaskAsync(Guid projectId, Guid taskId, CancellationToken ct)
    {
        if ((await schedules.GetTasksAsync(projectId, ct)).All(t => t.Id != taskId))
            throw new NotFoundException("Tarefa não encontrada neste cronograma.");
    }

    private async Task<ChecklistItem> FindAsync(Guid projectId, Guid itemId, CancellationToken ct)
        => await items.GetAsync(projectId, itemId, ct) ?? throw new NotFoundException("Sub-tarefa não encontrada.");

    private async Task<IReadOnlyList<ChecklistItemResponse>> ListOfTaskAsync(Guid projectId, Guid taskId, CancellationToken ct)
        => (await items.ListByTaskAsync(projectId, taskId, ct)).Select(ChecklistItemResponse.From).ToList();
}
