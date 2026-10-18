using Kronyx.Application.Common;
using Kronyx.Application.Notifications;
using Kronyx.Domain.Notifications;
using Kronyx.Domain.Expenses;
using Kronyx.Domain.Projects;

namespace Kronyx.Application.Expenses;

public class ExpenseService(IExpenseRepository repository, IProjectRepository projects, INotificationPublisher notifier, ICurrentUser user) : IExpenseService
{
    public async Task<ExpensesResponse> ListAsync(Guid projectId, CancellationToken ct = default)
    {
        await EnsureProjectAsync(projectId, ct);
        var items = await repository.ListAsync(projectId, ct);
        return new(items.Select(ExpenseResponse.From).ToList(), ExpenseSummary.Of(items));
    }

    public async Task<ExpenseResponse> CreateAsync(Guid projectId, ExpenseRequest r, CancellationToken ct = default)
    {
        await EnsureProjectAsync(projectId, ct);
        var expense = ProjectExpense.Create(projectId, r.Name, r.Nature, r.Behavior, r.UnitValue, r.Quantity, r.Unit, r.Date, r.Status, r.Notes, r.IsRecurring, r.Recurrence);
        await repository.AddAsync(expense, ct);
        await repository.SaveChangesAsync(ct);
        Notify(projectId, "Novo custo cadastrado", expense);
        return ExpenseResponse.From(expense);
    }

    public async Task<ExpenseResponse> UpdateAsync(Guid projectId, Guid id, ExpenseRequest r, CancellationToken ct = default)
    {
        var expense = await FindAsync(projectId, id, ct);
        var oldTotal = expense.Total;
        expense.Update(r.Name, r.Nature, r.Behavior, r.UnitValue, r.Quantity, r.Unit, r.Date, r.Status, r.Notes, r.IsRecurring, r.Recurrence);
        await repository.SaveChangesAsync(ct);
        Notify(projectId, "Custo alterado", expense, oldTotal);
        return ExpenseResponse.From(expense);
    }

    public async Task DeleteAsync(Guid projectId, Guid id, CancellationToken ct = default)
    {
        var expense = await FindAsync(projectId, id, ct);
        repository.Remove(expense);
        await repository.SaveChangesAsync(ct);
        Notify(projectId, "Custo removido", expense);
    }

    private static string M(decimal v) => v.ToString("C2", System.Globalization.CultureInfo.GetCultureInfo("pt-BR"));

    private void Notify(Guid projectId, string title, ProjectExpense e, decimal? oldTotal = null)
        => notifier.Publish(NotificationEvents.Of(projectId, NotificationCategory.Financial, $"{title}: {e.Name}", user.Login,
            $"{e.Name} · {e.Nature} · {(e.Behavior == ExpenseBehavior.Fixed ? "fixo" : "variável")}{(e.IsRecurring ? " recorrente" : "")} · {(oldTotal is { } o && o != e.Total ? $"{M(o)} → {M(e.Total)}" : M(e.Total))} · {(e.Status == ExpenseStatus.Incurred ? "realizado" : "previsto")}"));

    private async Task EnsureProjectAsync(Guid projectId, CancellationToken ct)
    {
        if (await projects.GetByIdAsync(projectId, ct) is null) throw new NotFoundException("Projeto não encontrado.");
    }

    private async Task<ProjectExpense> FindAsync(Guid projectId, Guid id, CancellationToken ct)
        => await repository.GetByIdAsync(projectId, id, ct) ?? throw new NotFoundException("Custo não encontrado.");
}
