using Kronyx.Domain.Boards;
using Kronyx.Domain.Expenses;
using Kronyx.Domain.Resources;
using Kronyx.Domain.Schedules;

namespace Kronyx.Domain.Templates;

/// <param name="Predecessor">Posição (0-based) da predecessora na lista de tarefas do modelo.</param>
public record TemplateDependency(int Predecessor, DependencyType Type, int LagDays);

/// <param name="StartOffsetDays">Dias corridos entre o início desejado da tarefa e o da primeira tarefa do modelo.</param>
public record TemplateTask(int Level, string Name, int DurationDays, int StartOffsetDays, string ResourceNames, string Notes, IReadOnlyList<TemplateDependency> Dependencies);

public record TemplateColumn(string Name, string Color, BoardStatus Category, int? WipLimit);

public record TemplateResource(string Name, string Role, decimal HourlyRate);

/// <param name="DateOffsetDays">Dias corridos entre a data do custo e a data-âncora do modelo (início da primeira tarefa).</param>
public record TemplateExpense(string Name, ExpenseNature Nature, ExpenseBehavior Behavior, decimal UnitValue, decimal Quantity, string Unit,
    int DateOffsetDays, bool IsRecurring, ExpenseRecurrence? Recurrence, string Notes);

/// <summary>
/// Retrato reaproveitável de um projeto: cronograma (com vínculos e recursos), colunas do quadro e custos.
/// Datas são guardadas como deslocamentos, para o modelo poder começar em qualquer dia.
/// </summary>
public record TemplateContent(
    IReadOnlyList<TemplateTask> Tasks,
    IReadOnlyList<TemplateColumn> Columns,
    IReadOnlyList<TemplateResource> Resources,
    IReadOnlyList<TemplateExpense> Expenses)
{
    public static readonly TemplateContent Empty = new([], [], [], []);

    public static TemplateContent Capture(
        IEnumerable<ScheduleTask> tasks, IEnumerable<BoardColumn> columns, IEnumerable<Resource> resources, IEnumerable<ProjectExpense> expenses)
    {
        var ordered = tasks.OrderBy(t => t.Position).ToList();
        var expenseList = expenses.ToList();
        var anchor = ordered.Count > 0 ? ordered.Min(t => t.PlannedStart)
            : expenseList.Count > 0 ? expenseList.Min(e => e.Date)
            : default;
        var index = ordered.Select((t, i) => (t.Id, i)).ToDictionary(x => x.Id, x => x.i);

        return new(
            ordered.Select(t => new TemplateTask(t.Level, t.Name, t.DurationDays, t.PlannedStart.DayNumber - anchor.DayNumber, t.ResourceNames, t.Notes,
                t.Dependencies.Where(d => index.ContainsKey(d.PredecessorId)).Select(d => new TemplateDependency(index[d.PredecessorId], d.Type, d.LagDays)).ToList())).ToList(),
            columns.OrderBy(c => c.Position).Select(c => new TemplateColumn(c.Name, c.Color, c.Category, c.WipLimit)).ToList(),
            resources.OrderBy(r => r.Name).Select(r => new TemplateResource(r.Name, r.Role, r.HourlyRate)).ToList(),
            expenseList.OrderBy(e => e.Date).Select(e => new TemplateExpense(e.Name, e.Nature, e.Behavior, e.UnitValue, e.Quantity, e.Unit,
                e.Date.DayNumber - anchor.DayNumber, e.IsRecurring, e.Recurrence, e.Notes)).ToList());
    }
}
