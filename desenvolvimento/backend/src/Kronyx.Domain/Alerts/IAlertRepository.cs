using Kronyx.Domain.Schedules;

namespace Kronyx.Domain.Alerts;

public interface IAlertRepository
{
    /// <summary>Projetos (opcionalmente só um) com a data da última atividade registrada.</summary>
    Task<IReadOnlyList<ProjectActivity>> ListActivityAsync(Guid? projectId, CancellationToken ct = default);

    /// <summary>Tarefas dos projetos informados, agrupadas por projeto e na ordem do cronograma.</summary>
    Task<IReadOnlyDictionary<Guid, IReadOnlyList<ScheduleTask>>> ListTasksAsync(IReadOnlyCollection<Guid> projectIds, CancellationToken ct = default);

    /// <summary>Última atualização de acompanhamento de cada tarefa dos projetos informados, a partir de <paramref name="since"/>.</summary>
    Task<TaskTrackingHistory> ListTrackingAsync(IReadOnlyCollection<Guid> projectIds, DateOnly since, CancellationToken ct = default);
}
