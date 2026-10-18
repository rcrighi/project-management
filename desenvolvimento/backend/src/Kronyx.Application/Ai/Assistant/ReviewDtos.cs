namespace Kronyx.Application.Ai.Assistant;

public enum ReviewSeverity { Low, Medium, High }

/// <summary>Ajustes que o assistente pode propor e que, depois de aprovados, são aplicados ao cronograma.</summary>
public enum AdjustmentType { ChangeDuration, ChangeStart, AssignResource, AddDependency, RemoveDependency, AddTask }

public record ScheduleRisk(string Title, ReviewSeverity Severity, string Description, string? Evidence, IReadOnlyList<int> Rows);

/// <summary>
/// Um ajuste proposto, já resolvido contra o cronograma atual (ids reais). <c>ExpectedCurrent</c> guarda o valor que a IA viu:
/// se ele mudar antes da aprovação, o ajuste é recusado em vez de sobrescrever o trabalho de outra pessoa.
/// </summary>
public record ScheduleAdjustment(
    string Id, AdjustmentType Type, string Title, string Rationale,
    Guid? TaskId, int? TaskRow, string? TaskName,
    int? DurationDays, DateOnly? Start, string? Resources,
    Guid? PredecessorId, int? PredecessorRow, string? PredecessorName, int? LagDays,
    string? NewTaskName, string? NewTaskNotes,
    string CurrentText, string ProposedText, string ExpectedCurrent);

public record ScheduleReview(string Summary, IReadOnlyList<ScheduleRisk> Risks, IReadOnlyList<ScheduleAdjustment> Adjustments, int Discarded);

public record ApplyAdjustmentRequest(Guid ProjectId, ScheduleAdjustment Adjustment);

public record ApplyAdjustmentResponse(string Message, DateOnly? ProjectFinishBefore, DateOnly? ProjectFinishAfter, DateOnly? TaskFinishBefore, DateOnly? TaskFinishAfter);
