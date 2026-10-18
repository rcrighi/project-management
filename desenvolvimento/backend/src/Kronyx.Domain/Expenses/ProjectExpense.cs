using Kronyx.Domain.Common;

namespace Kronyx.Domain.Expenses;

/// <summary>Capex = investimento (aquisição, implantação); Opex = custo operacional recorrente (licenças, hospedagem, suporte).</summary>
public enum ExpenseNature { Capex, Opex }

/// <summary>Fixo = valor único independente do uso; Variável = valor unitário × quantidade.</summary>
public enum ExpenseBehavior { Fixed, Variable }

/// <summary>Frequência com que um custo variável recorrente se repete (cada ocorrência custa valor unitário × quantidade).</summary>
public enum ExpenseRecurrence { Weekly, Monthly, Quarterly, Semiannual, Annual }

/// <summary>Previsto ainda não ocorreu; Realizado já foi gasto (entra no valor executado do projeto).</summary>
public enum ExpenseStatus { Planned, Incurred }

/// <summary>Custo do projeto além da mão de obra dos recursos do cronograma.</summary>
public class ProjectExpense : Entity
{
    public const int MaxNameLength = 150, MaxUnitLength = 30, MaxNotesLength = 500;
    public const decimal MaxValue = 1_000_000_000m, MaxQuantity = 1_000_000m;

    public Guid ProjectId { get; private set; }
    public string Name { get; private set; } = string.Empty;
    public ExpenseNature Nature { get; private set; }
    public ExpenseBehavior Behavior { get; private set; }
    /// <summary>Valor total (fixo) ou valor de uma unidade (variável).</summary>
    public decimal UnitValue { get; private set; }
    /// <summary>Sempre 1 em custos fixos.</summary>
    public decimal Quantity { get; private set; } = 1;
    public string Unit { get; private set; } = string.Empty;
    /// <summary>Data prevista ou de ocorrência do gasto.</summary>
    public DateOnly Date { get; private set; }
    /// <summary>Só custos variáveis podem ser recorrentes.</summary>
    public bool IsRecurring { get; private set; }
    public ExpenseRecurrence? Recurrence { get; private set; }
    public ExpenseStatus Status { get; private set; }
    public string Notes { get; private set; } = string.Empty;
    public DateTime CreatedAt { get; private set; } = DateTime.UtcNow;

    /// <summary>Valor de uma ocorrência.</summary>
    public decimal Total => Math.Round(UnitValue * Quantity, 2);

    /// <summary>Fator para converter uma ocorrência em custo mensal equivalente.</summary>
    public static decimal MonthlyFactor(ExpenseRecurrence r) => r switch
    {
        ExpenseRecurrence.Weekly => 52m / 12m,
        ExpenseRecurrence.Monthly => 1m,
        ExpenseRecurrence.Quarterly => 1m / 3m,
        ExpenseRecurrence.Semiannual => 1m / 6m,
        _ => 1m / 12m,
    };

    /// <summary>Custo mensal equivalente de um custo recorrente (0 se não for recorrente).</summary>
    public decimal MonthlyEquivalent => IsRecurring && Recurrence is { } r ? Math.Round(Total * MonthlyFactor(r), 2) : 0;

    private ProjectExpense() { }

    public static ProjectExpense Create(Guid projectId, string name, ExpenseNature nature, ExpenseBehavior behavior, decimal unitValue, decimal quantity,
        string? unit, DateOnly date, ExpenseStatus status, string? notes, bool isRecurring = false, ExpenseRecurrence? recurrence = null)
    {
        var expense = new ProjectExpense { ProjectId = projectId };
        expense.Update(name, nature, behavior, unitValue, quantity, unit, date, status, notes, isRecurring, recurrence);
        return expense;
    }

    public void Update(string name, ExpenseNature nature, ExpenseBehavior behavior, decimal unitValue, decimal quantity,
        string? unit, DateOnly date, ExpenseStatus status, string? notes, bool isRecurring = false, ExpenseRecurrence? recurrence = null)
    {
        if (string.IsNullOrWhiteSpace(name)) throw new DomainException("A descrição do custo é obrigatória.");
        if (name.Trim().Length > MaxNameLength) throw new DomainException($"A descrição deve ter no máximo {MaxNameLength} caracteres.");
        if (!Enum.IsDefined(nature)) throw new DomainException("Tipo de custo inválido (Capex ou Opex).");
        if (!Enum.IsDefined(behavior)) throw new DomainException("Comportamento do custo inválido (fixo ou variável).");
        if (!Enum.IsDefined(status)) throw new DomainException("Situação do custo inválida.");
        if (unitValue < 0 || unitValue > MaxValue) throw new DomainException("O valor deve estar entre 0 e 1.000.000.000.");
        var qty = behavior == ExpenseBehavior.Fixed ? 1m : quantity;
        if (qty <= 0 || qty > MaxQuantity) throw new DomainException("A quantidade deve ser maior que 0 e no máximo 1.000.000.");
        if (Math.Round(unitValue * qty, 2) > MaxValue) throw new DomainException("O valor total do custo ultrapassa 1.000.000.000.");
        var recurring = isRecurring && behavior == ExpenseBehavior.Variable;
        if (recurring && (recurrence is null || !Enum.IsDefined(recurrence.Value))) throw new DomainException("Informe a recorrência do custo (semanal, mensal, trimestral, semestral ou anual).");
        var u = (unit ?? string.Empty).Trim();
        if (u.Length > MaxUnitLength) throw new DomainException($"A unidade deve ter no máximo {MaxUnitLength} caracteres.");
        var n = (notes ?? string.Empty).Trim();
        if (n.Length > MaxNotesLength) throw new DomainException($"As observações devem ter no máximo {MaxNotesLength} caracteres.");

        Name = name.Trim();
        Nature = nature;
        Behavior = behavior;
        UnitValue = Math.Round(unitValue, 2);
        Quantity = Math.Round(qty, 4);
        Unit = behavior == ExpenseBehavior.Fixed ? string.Empty : u;
        Date = date;
        Status = status;
        Notes = n;
        IsRecurring = recurring;
        Recurrence = recurring ? recurrence : null;
    }
}
