using Kronyx.Domain.Expenses;

namespace Kronyx.Application.Expenses;

public record ExpenseRequest(
    string Name, ExpenseNature Nature, ExpenseBehavior Behavior, decimal UnitValue, decimal Quantity,
    string? Unit, DateOnly Date, ExpenseStatus Status, string? Notes, bool IsRecurring = false, ExpenseRecurrence? Recurrence = null);

public record ExpenseResponse(
    Guid Id, string Name, ExpenseNature Nature, ExpenseBehavior Behavior, decimal UnitValue, decimal Quantity,
    string Unit, DateOnly Date, ExpenseStatus Status, string Notes, decimal Total, DateTime CreatedAt,
    bool IsRecurring, ExpenseRecurrence? Recurrence, decimal MonthlyEquivalent)
{
    public static ExpenseResponse From(ProjectExpense e)
        => new(e.Id, e.Name, e.Nature, e.Behavior, e.UnitValue, e.Quantity, e.Unit, e.Date, e.Status, e.Notes, e.Total, e.CreatedAt, e.IsRecurring, e.Recurrence, e.MonthlyEquivalent);
}

/// <summary>Totais dos custos adicionais do projeto, por tipo, comportamento e situação.</summary>
public record ExpenseSummary(decimal Total, decimal Capex, decimal Opex, decimal Fixed, decimal Variable, decimal Incurred, decimal Planned, int Count,
    /// <summary>Custo mensal equivalente dos custos recorrentes (semanal, trimestral etc. convertidos para mês) e quantidade deles.</summary>
    decimal RecurringMonthly, int RecurringCount)
{
    public static ExpenseSummary Of(IEnumerable<ProjectExpense> items)
    {
        var list = items.ToList();
        decimal Sum(Func<ProjectExpense, bool> where) => list.Where(where).Sum(e => e.Total);
        return new(Sum(_ => true), Sum(e => e.Nature == ExpenseNature.Capex), Sum(e => e.Nature == ExpenseNature.Opex),
            Sum(e => e.Behavior == ExpenseBehavior.Fixed), Sum(e => e.Behavior == ExpenseBehavior.Variable),
            Sum(e => e.Status == ExpenseStatus.Incurred), Sum(e => e.Status == ExpenseStatus.Planned), list.Count,
            Math.Round(list.Sum(e => e.MonthlyEquivalent), 2), list.Count(e => e.IsRecurring));
    }
}

public record ExpensesResponse(IReadOnlyList<ExpenseResponse> Items, ExpenseSummary Summary);
