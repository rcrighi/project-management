namespace Kronyx.Application.Expenses;

public interface IExpenseService
{
    Task<ExpensesResponse> ListAsync(Guid projectId, CancellationToken ct = default);
    Task<ExpenseResponse> CreateAsync(Guid projectId, ExpenseRequest request, CancellationToken ct = default);
    Task<ExpenseResponse> UpdateAsync(Guid projectId, Guid id, ExpenseRequest request, CancellationToken ct = default);
    Task DeleteAsync(Guid projectId, Guid id, CancellationToken ct = default);
}
