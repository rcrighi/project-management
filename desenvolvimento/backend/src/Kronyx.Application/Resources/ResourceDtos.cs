using Kronyx.Domain.Resources;

namespace Kronyx.Application.Resources;

public record ResourceRequest(string Name, string? Role, decimal HourlyRate);

public record ResourceResponse(Guid Id, string Name, string Role, decimal HourlyRate, DateTime CreatedAt)
{
    public static ResourceResponse From(Resource r) => new(r.Id, r.Name, r.Role, r.HourlyRate, r.CreatedAt);
}

public record TaskCostResponse(Guid TaskId, decimal Hours, decimal Cost, decimal ExecutedCost);

public record ResourceCostResponse(Guid ResourceId, string Name, decimal HourlyRate, decimal Hours, decimal Cost, decimal ExecutedCost);

/// <summary>Custo estimado: horas = duração (dias úteis) × 8 h, por recurso citado na tarefa e cadastrado.</summary>
/// <summary>Custo adicional (Capex/Opex) dentro do custo do projeto, com a data para a curva de custo.</summary>
public record ExpenseCostItem(Guid Id, string Name, string Nature, string Behavior, DateOnly Date, bool Incurred, decimal Total, string? Recurrence, decimal MonthlyEquivalent);

public record ProjectCostResponse(
    /// <summary>Custo estimado total: mão de obra (recursos × duração) + outros custos (Capex/Opex).</summary>
    decimal TotalCost, decimal TotalHours,
    /// <summary>Parte do custo estimado já executada: custo de cada tarefa × % concluído.</summary>
    decimal ExecutedCost,
    /// <summary>Parte do custo estimado que vem da mão de obra e dos custos adicionais.</summary>
    decimal LaborCost, decimal OtherCost, decimal OtherIncurred, decimal Capex, decimal Opex, decimal FixedCost, decimal VariableCost,
    /// <summary>Custo mensal equivalente dos custos variáveis recorrentes (para acompanhar o custo contínuo após a implantação).</summary>
    decimal RecurringMonthly,
    /// <summary>Valor planejado (orçamento) e valor de retorno informados no cadastro do projeto.</summary>
    decimal PlannedValue, decimal ReturnValue,
    IReadOnlyList<TaskCostResponse> Tasks, IReadOnlyList<ResourceCostResponse> Resources,
    /// <summary>Nomes citados nas tarefas que não existem no cadastro (não entram no custo).</summary>
    IReadOnlyList<string> UnregisteredNames,
    IReadOnlyList<ExpenseCostItem> Expenses);
