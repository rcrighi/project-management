using Kronyx.Domain.Projects;
using Kronyx.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Kronyx.Infrastructure.Projects;

public class ProjectRepository(AppDbContext db) : IProjectRepository
{
    public async Task<ProjectPage> ListAsync(string? search, IReadOnlyCollection<Guid>? groupIds, int page, int pageSize, CancellationToken ct = default)
    {
        var query = db.Projects.AsNoTracking();
        if (groupIds is not null)
            query = query.Where(p => p.GroupId != null && groupIds.Contains(p.GroupId.Value));
        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.ToLower();
            query = query.Where(p => p.Name.ToLower().Contains(term) || p.Version.ToLower().Contains(term));
        }

        var total = await query.CountAsync(ct);
        var items = await query.OrderBy(p => p.Name).ThenBy(p => p.CreatedAt)
            .Skip((page - 1) * pageSize).Take(pageSize).ToListAsync(ct);
        return new ProjectPage(items, total);
    }

    public Task<Project?> GetByIdAsync(Guid id, CancellationToken ct = default)
        => db.Projects.FirstOrDefaultAsync(p => p.Id == id, ct);

    public async Task AddAsync(Project project, CancellationToken ct = default) => await db.Projects.AddAsync(project, ct);

    public void Remove(Project project) => db.Projects.Remove(project);

    public async Task<IReadOnlyList<ProjectGroup>> ListGroupsAsync(CancellationToken ct = default)
        => await db.ProjectGroups.AsNoTracking().OrderBy(g => g.Name).ToListAsync(ct);

    public Task<ProjectGroup?> GetGroupAsync(Guid id, CancellationToken ct = default)
        => db.ProjectGroups.FirstOrDefaultAsync(g => g.Id == id, ct);

    public async Task AddGroupAsync(ProjectGroup group, CancellationToken ct = default) => await db.ProjectGroups.AddAsync(group, ct);

    public void RemoveGroup(ProjectGroup group) => db.ProjectGroups.Remove(group);

    public Task SaveChangesAsync(CancellationToken ct = default) => db.SaveChangesAsync(ct);
}
