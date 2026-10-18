using Kronyx.Domain.Expenses;
using Kronyx.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Kronyx.Infrastructure.Expenses;

public class ExpenseRepository(AppDbContext db) : IExpenseRepository
{
    public Task<ProjectExpense?> GetByIdAsync(Guid projectId, Guid id, CancellationToken ct = default)
        => db.ProjectExpenses.FirstOrDefaultAsync(e => e.ProjectId == projectId && e.Id == id, ct);

    public async Task<IReadOnlyList<ProjectExpense>> ListAsync(Guid projectId, CancellationToken ct = default)
        => await db.ProjectExpenses.AsNoTracking().Where(e => e.ProjectId == projectId).OrderBy(e => e.Date).ThenBy(e => e.Name).ToListAsync(ct);

    public async Task AddAsync(ProjectExpense expense, CancellationToken ct = default) => await db.ProjectExpenses.AddAsync(expense, ct);

    public void Remove(ProjectExpense expense) => db.ProjectExpenses.Remove(expense);

    public Task SaveChangesAsync(CancellationToken ct = default) => db.SaveChangesAsync(ct);
}
