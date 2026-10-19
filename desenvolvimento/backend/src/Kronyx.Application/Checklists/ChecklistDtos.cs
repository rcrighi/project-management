using Kronyx.Domain.Checklists;

namespace Kronyx.Application.Checklists;

public record ChecklistItemRequest(string Title, ChecklistStatus Status);

public record ChecklistItemResponse(Guid Id, Guid TaskId, string Title, ChecklistStatus Status, int Position, DateTime CreatedAt, string CreatedBy, DateTime? StartedAt, DateTime? CompletedAt)
{
    public static ChecklistItemResponse From(ChecklistItem i) => new(i.Id, i.TaskId, i.Title, i.Status, i.Position, i.CreatedAt, i.CreatedBy, i.StartedAt, i.CompletedAt);
}
