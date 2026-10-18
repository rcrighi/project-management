using Kronyx.Application.Ai.Assistant;

namespace Kronyx.Application.Ai.Repository;

/// <summary>Quanto do repositório cada análise técnica precisa ler.</summary>
public record RepositoryReadPlan(SampleFocus Focus, int CodeFiles, bool Vulnerabilities);

public static class RepositoryActions
{
    public static bool IsRepository(AssistantAction action) => action is
        AssistantAction.CodeReview or AssistantAction.ArchitectureAnalysis or AssistantAction.SecurityReview or AssistantAction.TechnicalDebt
        or AssistantAction.RepositoryHealth or AssistantAction.DependenciesAnalysis or AssistantAction.TestsAndPipeline or AssistantAction.TechnicalOnboarding;

    public static RepositoryReadPlan PlanFor(AssistantAction action) => action switch
    {
        AssistantAction.CodeReview => new(SampleFocus.General, 14, false),
        AssistantAction.ArchitectureAnalysis => new(SampleFocus.Architecture, 10, false),
        AssistantAction.SecurityReview => new(SampleFocus.Security, 14, true),
        AssistantAction.TechnicalDebt => new(SampleFocus.General, 12, false),
        AssistantAction.RepositoryHealth => new(SampleFocus.None, 0, true),
        AssistantAction.DependenciesAnalysis => new(SampleFocus.None, 0, true),
        AssistantAction.TestsAndPipeline => new(SampleFocus.Tests, 6, false),
        AssistantAction.TechnicalOnboarding => new(SampleFocus.Architecture, 8, false),
        _ => new(SampleFocus.None, 0, false),
    };
}
