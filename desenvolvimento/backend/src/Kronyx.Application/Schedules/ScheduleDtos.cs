using Kronyx.Domain.Impacts;
using Kronyx.Domain.Schedules;

namespace Kronyx.Application.Schedules;

public record ImpactResponse(
    Guid Id, Guid TaskId, ImpactCategory Category, ImpactSeverity Severity, string Description, int DelayDays,
    bool Resolved, DateTime CreatedAt, DateTime? ResolvedAt, string CreatedBy, string? Reason = null);

public record DependencyRequest(Guid TaskId, DependencyType Type, int LagDays);

public record AddTaskRequest(string? Name, Guid? AfterTaskId, int DurationDays = 1);

public record UpdateTaskRequest(
    string Name, int DurationDays, DateOnly Start, int PercentComplete,
    string? ResourceNames, string? Notes, IReadOnlyList<DependencyRequest>? Predecessors);

/// <param name="ShiftDays">Dias corridos somados às datas da cópia (negativo = antecipa); 0 mantém as datas.</param>
public record DuplicateTaskRequest(int ShiftDays = 0);

public record MoveTaskRequest(MoveDirection Direction);

public record SetStatusRequest(Guid ColumnId);

public record BoardColumnResponse(Guid Id, string Name, string Color, BoardStatus Category, int? WipLimit, int Position);

public record DependencyResponse(Guid TaskId, int RowNumber, DependencyType Type, int LagDays);

public record ScheduleTaskResponse(
    Guid Id, int RowNumber, string Wbs, int Level, string Name, int DurationDays,
    DateOnly Start, DateOnly Finish, int PercentComplete, string ResourceNames, string Notes,
    bool IsSummary, bool IsMilestone, BoardStatus Status, Guid? ColumnId, IReadOnlyList<DependencyResponse> Predecessors, IReadOnlyList<ImpactResponse> Impacts,
    /// <summary>Início desejado (não antes de). O <c>Start</c> pode ser maior quando uma predecessora empurra a tarefa.</summary>
    DateOnly PlannedStart,
    /// <summary>Datas da baseline (nulas se a tarefa não está em nenhuma baseline).</summary>
    DateOnly? BaselineStart, DateOnly? BaselineFinish,
    /// <summary>Folga total em dias úteis e se a tarefa está no caminho crítico.</summary>
    int SlackDays, bool IsCritical);

public record ScheduleResponse(
    Guid ProjectId, string ProjectName, DateOnly? Start, DateOnly? Finish, int PercentComplete,
    IReadOnlyList<ScheduleTaskResponse> Tasks, IReadOnlyList<BoardColumnResponse> Columns, bool HasBaseline);
