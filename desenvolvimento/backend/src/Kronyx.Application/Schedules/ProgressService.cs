using Kronyx.Application.Common;
using Kronyx.Domain.Progress;
using Kronyx.Domain.Projects;

namespace Kronyx.Application.Schedules;

public class ProgressService(IProgressRepository progress, IProjectRepository projects) : IProgressService
{
    public async Task<IReadOnlyList<ProgressPointResponse>> HistoryAsync(Guid projectId, CancellationToken ct = default)
    {
        if (await projects.GetByIdAsync(projectId, ct) is null) throw new NotFoundException("Projeto não encontrado.");
        return (await progress.ListAsync(projectId, ct))
            .Select(s => new ProgressPointResponse(s.Date, s.PercentComplete, s.TotalTasks, s.DoneTasks)).ToList();
    }
}
