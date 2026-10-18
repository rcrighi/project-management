using Kronyx.Domain.Templates;
using Kronyx.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Kronyx.Infrastructure.Templates;

public class ProjectTemplateRepository(AppDbContext db) : IProjectTemplateRepository
{
    public async Task<IReadOnlyList<ProjectTemplate>> ListAsync(CancellationToken ct = default)
        => await db.ProjectTemplates.AsNoTracking().OrderBy(t => t.Name).ToListAsync(ct);

    public Task<ProjectTemplate?> GetByIdAsync(Guid id, CancellationToken ct = default)
        => db.ProjectTemplates.FirstOrDefaultAsync(t => t.Id == id, ct);

    public Task<bool> NameExistsAsync(string name, CancellationToken ct = default)
    {
        var lower = name.Trim().ToLower();
        return db.ProjectTemplates.AnyAsync(t => t.Name.ToLower() == lower, ct);
    }

    public async Task AddAsync(ProjectTemplate template, CancellationToken ct = default) => await db.ProjectTemplates.AddAsync(template, ct);

    public void Remove(ProjectTemplate template) => db.ProjectTemplates.Remove(template);

    public Task SaveChangesAsync(CancellationToken ct = default) => db.SaveChangesAsync(ct);
}
