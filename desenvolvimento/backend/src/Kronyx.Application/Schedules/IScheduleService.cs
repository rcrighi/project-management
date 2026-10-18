namespace Kronyx.Application.Schedules;

/// <summary>Toda operação devolve o cronograma completo já recalculado (as datas de outras tarefas podem mudar).</summary>
public interface IScheduleService
{
    Task<ScheduleResponse> GetAsync(Guid projectId, CancellationToken ct = default);
    Task<ScheduleResponse> AddTaskAsync(Guid projectId, AddTaskRequest request, CancellationToken ct = default);
    Task<ScheduleResponse> UpdateTaskAsync(Guid projectId, Guid taskId, UpdateTaskRequest request, CancellationToken ct = default);
    Task<ScheduleResponse> DeleteTaskAsync(Guid projectId, Guid taskId, CancellationToken ct = default);
    /// <summary>Duplica a tarefa e suas subtarefas logo após o bloco original, deslocando as datas se pedido.</summary>
    Task<ScheduleResponse> DuplicateTaskAsync(Guid projectId, Guid taskId, DuplicateTaskRequest request, CancellationToken ct = default);
    Task<ScheduleResponse> IndentAsync(Guid projectId, Guid taskId, CancellationToken ct = default);
    Task<ScheduleResponse> OutdentAsync(Guid projectId, Guid taskId, CancellationToken ct = default);
    Task<ScheduleResponse> SetStatusAsync(Guid projectId, Guid taskId, SetStatusRequest request, CancellationToken ct = default);
    Task<ScheduleResponse> MoveAsync(Guid projectId, Guid taskId, MoveTaskRequest request, CancellationToken ct = default);
    Task<ScheduleResponse> SaveBaselineAsync(Guid projectId, CancellationToken ct = default);
    Task<ScheduleResponse> ClearBaselineAsync(Guid projectId, CancellationToken ct = default);
    /// <summary>Reagenda o cronograma com os calendários atuais e grava as datas (usado quando os calendários mudam).</summary>
    Task RecalculateAsync(Guid projectId, CancellationToken ct = default);
}
