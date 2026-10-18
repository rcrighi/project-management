namespace Kronyx.Domain.Expenses;

public interface IExpenseRepository
{
    Task<ProjectExpense?> GetByIdAsync(Guid projectId, Guid id, CancellationToken ct = default);
    Task<IReadOnlyList<ProjectExpense>> ListAsync(Guid projectId, CancellationToken ct = default);
    Task AddAsync(ProjectExpense expense, CancellationToken ct = default);
    void Remove(ProjectExpense expense);
    Task SaveChangesAsync(CancellationToken ct = default);
}
