using Kronyx.Application.Common;
using Kronyx.Application.Schedules;
using Kronyx.Domain.Boards;
using Kronyx.Domain.Impacts;
using Kronyx.Domain.Projects;
using Kronyx.Domain.Schedules;

namespace Kronyx.Application.Boards;

public class BoardService(IBoardRepository boards, IScheduleRepository schedules, IImpactRepository impacts, IProjectRepository projects, Kronyx.Application.Calendars.ICalendarProvider calendars) : IBoardService
{
    public async Task<ScheduleResponse> ConfigureAsync(Guid projectId, ConfigureBoardRequest request, CancellationToken ct = default)
    {
        var project = await projects.GetByIdAsync(projectId, ct) ?? throw new NotFoundException("Projeto não encontrado.");
        var schedule = new Schedule(projectId, await schedules.GetTasksAsync(projectId, ct), await calendars.GetAsync(projectId, ct));
        var board = new Board(projectId, await boards.GetColumnsAsync(projectId, ct));

        // Onde cada card estava antes da mudança.
        var before = schedule.Tasks.Where(t => !schedule.IsSummary(t)).ToDictionary(t => t.Id, t => board.ColumnFor(t).Id);

        board.Configure(request.Columns.Select(c => new ColumnEdit(c.Id, c.Name, c.Color, c.Category, c.WipLimit)).ToList());
        var removed = board.Removed.ToDictionary(c => c.Id);

        schedule.ApplyBoardChange(task =>
        {
            var oldId = before[task.Id];
            var target = removed.TryGetValue(oldId, out var gone) ? Destination(gone, request.Reassign, board) : board.Find(oldId)!;
            return target.Category != task.Status || task.ColumnId != target.Id ? (target.Category, target.Id) : null;
        });

        await boards.AddRangeAsync(board.Added, ct);
        boards.RemoveRange(board.Removed);
        await boards.SaveChangesAsync(ct);
        return ScheduleMapper.ToResponse(project, schedule, board, await impacts.ListByProjectAsync(projectId, ct));
    }

    /// <summary>Coluna escolhida para receber os cards; sem escolha válida, a primeira do mesmo estado (ou a primeira do board).</summary>
    private static BoardColumn Destination(BoardColumn removed, IReadOnlyDictionary<Guid, Guid>? reassign, Board board)
        => (reassign is not null && reassign.TryGetValue(removed.Id, out var id) ? board.Find(id) : null)
           ?? board.Columns.FirstOrDefault(c => c.Category == removed.Category)
           ?? board.Columns[0];
}
