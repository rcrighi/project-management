using Kronyx.Domain.Ai;

namespace Kronyx.Application.Ai.Assistant;

public enum AssistantAction { CreateSchedule, AnalyzeDelays, ProcessInsights, CorrectiveActions, ExecutiveSummary, Ask, ReviewSchedule, FinancialAnalysis, CostReduction, ProfitMaximization, FinancialScenarios,
    // análises técnicas dos repositórios do projeto
    CodeReview, ArchitectureAnalysis, SecurityReview, TechnicalDebt, RepositoryHealth, DependenciesAnalysis, TestsAndPipeline, TechnicalOnboarding }

/// <param name="RepositoryUrl">Nas análises técnicas: o repositório do projeto a analisar; nulo analisa todos.</param>
public record AssistantRunRequest(Guid AccountId, string? Model, AssistantAction Action, Guid? ProjectId, string? Input, string? RepositoryUrl = null);

/// <summary>Tarefa proposta pela IA. <c>Level</c>: 0 = fase, 1 = tarefa, 2 = subtarefa. <c>DependsOn</c>: posições (1, 2, …) de tarefas anteriores da lista.</summary>
public record SchedulePlanTask(string Name, int DurationDays, int Level, string? Resources, IReadOnlyList<int>? DependsOn, string? Notes);

public record SchedulePlan(IReadOnlyList<SchedulePlanTask> Tasks, string? Summary, IReadOnlyList<string>? Assumptions);

public record AssistantRunResponse(
    AssistantAction Action, string Content, SchedulePlan? Plan, AiProvider Provider, string Model, int DurationMs, bool ContextTruncated, string? Warning, ScheduleReview? Review = null,
    IReadOnlyList<Repository.RepositoryContextInfo>? Repositories = null);

public record ApplyPlanRequest(Guid ProjectId, SchedulePlan Plan);

public record ApplyPlanResponse(int Created, int Dependencies);

/// <summary>Chamada ao modelo de IA (API do provedor, servidor local ou CLI da assinatura).</summary>
public record AiCompletionRequest(AiProvider Provider, AiAuthMode AuthMode, string? BaseUrl, string? ApiKey, string? Model, string System, string User);

public interface IAiCompletion
{
    Task<string> CompleteAsync(AiCompletionRequest request, CancellationToken ct = default);
}
