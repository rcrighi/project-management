using Kronyx.Application.Attachments;
using Kronyx.Application.Audit;
using Kronyx.Application.Calendars;
using Kronyx.Application.Common;
using Kronyx.Application.Notifications;
using Kronyx.Application.Resources;
using Kronyx.Domain.Audit;
using Kronyx.Domain.Boards;
using Kronyx.Domain.Impacts;
using Kronyx.Domain.Progress;
using Kronyx.Domain.Projects;
using Kronyx.Domain.Schedules;

namespace Kronyx.Application.Schedules;

public class ScheduleService(IScheduleRepository schedules, IBoardRepository boards, IProgressRepository progress, IImpactRepository impactsRepo, IProjectRepository projects, IResourceService resources, ICalendarProvider calendars, INotificationPublisher notifier, IAuditRepository audit, ICurrentUser user, TimeProvider clock, AttachmentCleaner attachmentFiles) : IScheduleService
{
    public async Task<ScheduleResponse> GetAsync(Guid projectId, CancellationToken ct = default)
    {
        var (project, schedule, board) = await LoadAsync(projectId, ct);
        schedule.Recalculate();
        if (board.Added.Count > 0) await boards.AddRangeAsync(board.Added, ct);
        var response = ScheduleMapper.ToResponse(project, schedule, board, await impactsRepo.ListByProjectAsync(projectId, ct));
        // Ler o cronograma também registra o retrato do dia (só grava se algo mudou).
        var changed = await RecordProgressAsync(response, ct);
        if (changed || board.Added.Count > 0) await schedules.SaveChangesAsync(ct);
        return response;
    }

    public Task<ScheduleResponse> AddTaskAsync(Guid projectId, AddTaskRequest request, CancellationToken ct = default)
        => ChangeAsync(projectId, (s, _) => s.AddTask(request.AfterTaskId, request.Name, request.DurationDays, Today()), AuditAction.Created, null, ct);

    /// <summary>Recursos digitados na tarefa que ainda não existem no cadastro do projeto são cadastrados automaticamente.</summary>
    public async Task<ScheduleResponse> UpdateTaskAsync(Guid projectId, Guid taskId, UpdateTaskRequest request, CancellationToken ct = default)
    {
        var response = await ApplyTaskUpdateAsync(projectId, taskId, request, ct);
        await resources.EnsureRegisteredAsync(projectId, (request.ResourceNames ?? string.Empty).Split([',', ';']), ct);
        return response;
    }

    private Task<ScheduleResponse> ApplyTaskUpdateAsync(Guid projectId, Guid taskId, UpdateTaskRequest request, CancellationToken ct)
        => ChangeAsync(projectId, (s, _) => s.UpdateTask(taskId, new TaskEdit(
            request.Name, request.DurationDays, request.Start, request.PercentComplete, request.ResourceNames, request.Notes,
            (request.Predecessors ?? []).Select(p => new TaskDependency(p.TaskId, p.Type, p.LagDays)).ToList())), AuditAction.Updated, taskId, ct);

    public Task<ScheduleResponse> DeleteTaskAsync(Guid projectId, Guid taskId, CancellationToken ct = default)
        => ChangeAsync(projectId, (s, _) => s.RemoveTask(taskId), AuditAction.Deleted, taskId, ct);

    public Task<ScheduleResponse> DuplicateTaskAsync(Guid projectId, Guid taskId, DuplicateTaskRequest request, CancellationToken ct = default)
        => ChangeAsync(projectId, (s, _) => s.DuplicateTask(taskId, request.ShiftDays), AuditAction.Created, null, ct);

    public Task<ScheduleResponse> IndentAsync(Guid projectId, Guid taskId, CancellationToken ct = default)
        => ChangeAsync(projectId, (s, _) => s.Indent(taskId), AuditAction.Indented, taskId, ct);

    public Task<ScheduleResponse> OutdentAsync(Guid projectId, Guid taskId, CancellationToken ct = default)
        => ChangeAsync(projectId, (s, _) => s.Outdent(taskId), AuditAction.Outdented, taskId, ct);

    public Task<ScheduleResponse> MoveAsync(Guid projectId, Guid taskId, MoveTaskRequest request, CancellationToken ct = default)
        => ChangeAsync(projectId, (s, _) => s.Move(taskId, request.Direction), AuditAction.Moved, taskId, ct);

    /// <summary>Move o card para uma coluna do board; o estado do cronograma passa a ser o da coluna.</summary>
    public Task<ScheduleResponse> SetStatusAsync(Guid projectId, Guid taskId, SetStatusRequest request, CancellationToken ct = default)
        => ChangeAsync(projectId, (s, board) =>
        {
            var column = board.Find(request.ColumnId) ?? throw new NotFoundException("Coluna não encontrada.");
            s.SetStatus(taskId, column.Category, column.Id);
        }, AuditAction.StatusChanged, taskId, ct);

    /// <summary>Congela as datas atuais como baseline do projeto (substitui a anterior).</summary>
    public Task<ScheduleResponse> SaveBaselineAsync(Guid projectId, CancellationToken ct = default)
        => ChangeAsync(projectId, (s, _) => s.SaveBaseline(), AuditAction.Updated, null, ct);

    public Task<ScheduleResponse> ClearBaselineAsync(Guid projectId, CancellationToken ct = default)
        => ChangeAsync(projectId, (s, _) => s.ClearBaseline(), AuditAction.Updated, null, ct);

    /// <summary>Reagenda as tarefas depois que os calendários mudam, gravando as novas datas.</summary>
    public async Task RecalculateAsync(Guid projectId, CancellationToken ct = default)
    {
        var (_, schedule, _) = await LoadAsync(projectId, ct);
        schedule.Recalculate();
        await schedules.SaveChangesAsync(ct);
    }

    private DateOnly Today() => DateOnly.FromDateTime(clock.GetUtcNow().UtcDateTime);

    private async Task<ScheduleResponse> ChangeAsync(Guid projectId, Action<Schedule, Board> change, AuditAction action, Guid? target, CancellationToken ct)
    {
        var (project, schedule, board) = await LoadAsync(projectId, ct);
        var before = TaskAuditor.Snapshot(schedule, board);
        change(schedule, board);
        // Auditoria: compara o cronograma antes e depois (inclui o efeito em cascata sobre datas e resumos).
        var entries = TaskAuditor.Diff(projectId, before, TaskAuditor.Snapshot(schedule, board), target, action, user.Login, clock.GetUtcNow().UtcDateTime);
        await audit.AddRangeAsync(entries, ct); // em caso de erro nada é gravado: o contexto é descartado com a requisição

        await schedules.AddRangeAsync(schedule.Added, ct);
        schedules.RemoveRange(schedule.Removed);
        await boards.AddRangeAsync(board.Added, ct);

        // Os impactos de tarefas excluídas saem junto com elas.
        var impacts = await impactsRepo.ListByProjectAsync(projectId, ct);
        var removedIds = schedule.Removed.Select(t => t.Id).ToHashSet();
        var orphaned = impacts.Where(i => removedIds.Contains(i.TaskId)).ToList();
        impactsRepo.RemoveRange(orphaned);

        // Idem os arquivos anexados: saem do banco em cascata, os bytes em disco são apagados depois de gravar.
        var removedFiles = await attachmentFiles.OfTasksAsync(projectId, removedIds, ct);

        var response = ScheduleMapper.ToResponse(project, schedule, board, impacts.Except(orphaned).ToList());
        await RecordProgressAsync(response, ct);
        await schedules.SaveChangesAsync(ct);
        attachmentFiles.Discard(removedFiles);
        foreach (var n in NotificationEvents.FromAudit(projectId, entries, user.Login)) notifier.Publish(n);
        return response;
    }

    /// <summary>Atualiza o retrato de hoje: % geral e contagem de tarefas (folhas) concluídas.</summary>
    private Task<bool> RecordProgressAsync(ScheduleResponse response, CancellationToken ct)
    {
        var leaves = response.Tasks.Where(t => !t.IsSummary).ToList();
        return leaves.Count == 0
            ? Task.FromResult(false)
            : progress.RecordAsync(response.ProjectId, Today(), response.PercentComplete, leaves.Count, leaves.Count(t => t.PercentComplete == 100), ct);
    }

    private async Task<(Project Project, Schedule Schedule, Board Board)> LoadAsync(Guid projectId, CancellationToken ct)
    {
        var project = await projects.GetByIdAsync(projectId, ct) ?? throw new NotFoundException("Projeto não encontrado.");
        var schedule = new Schedule(projectId, await schedules.GetTasksAsync(projectId, ct), await calendars.GetAsync(projectId, ct));
        var board = new Board(projectId, await boards.GetColumnsAsync(projectId, ct));
        return (project, schedule, board);
    }
}
