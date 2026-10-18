using Kronyx.Domain.Alerts;

namespace Kronyx.Application.Alerts;

public record AlertResponse(AlertKind Kind, Guid ProjectId, string ProjectName, Guid? TaskId, string? TaskName, DateOnly? Finish, int Days)
{
    public static AlertResponse From(DeadlineAlert a) => new(a.Kind, a.ProjectId, a.ProjectName, a.TaskId, a.TaskName, a.Finish, a.Days);
}

/// <summary>Os limites usados aparecem na resposta para a tela explicar o critério (ex.: "sem atualização há 7 dias").</summary>
public record AlertsResponse(IReadOnlyList<AlertResponse> Items, int Overdue, int DueSoon, int Stale, int DueSoonDays, int StaleDays, int NoUpdate = 0);
