using Kronyx.Application.Projects;
using Kronyx.Domain.Projects;
using Kronyx.Domain.Templates;

namespace Kronyx.Application.Templates;

/// <param name="IncludeSchedule">Cronograma (tarefas, vínculos) e os recursos do projeto.</param>
/// <param name="IncludeBoard">Colunas do quadro, com cores e limites.</param>
/// <param name="IncludeExpenses">Custos do projeto (voltam como previstos).</param>
public record SaveTemplateRequest(string Name, string? Description, bool IncludeSchedule = true, bool IncludeBoard = true, bool IncludeExpenses = true);

/// <param name="Project">Cadastro do novo projeto (normalmente pré-preenchido com os dados do modelo).</param>
/// <param name="StartDate">Início da primeira tarefa e âncora das datas dos custos; nulo usa hoje.</param>
public record CreateFromTemplateRequest(ProjectRequest Project, DateOnly? StartDate = null);

public record TemplateResponse(Guid Id, string Name, string Description, ProjectType Type, string Version, decimal PlannedValue, decimal ReturnValue,
    string SourceProjectName, string CreatedBy, DateTime CreatedAt, int TaskCount, int ColumnCount, int ResourceCount, int ExpenseCount)
{
    public static TemplateResponse From(ProjectTemplate t) => new(t.Id, t.Name, t.Description, t.Type, t.Version, t.PlannedValue, t.ReturnValue,
        t.SourceProjectName, t.CreatedBy, t.CreatedAt, t.Content.Tasks.Count, t.Content.Columns.Count, t.Content.Resources.Count, t.Content.Expenses.Count);
}
