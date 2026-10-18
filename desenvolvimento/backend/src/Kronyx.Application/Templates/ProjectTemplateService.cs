using Kronyx.Application.Common;
using Kronyx.Application.Projects;
using Kronyx.Domain.Boards;
using Kronyx.Domain.Expenses;
using Kronyx.Domain.Projects;
using Kronyx.Domain.Resources;
using Kronyx.Domain.Schedules;
using Kronyx.Domain.Templates;

namespace Kronyx.Application.Templates;

public class ProjectTemplateService(
    IProjectTemplateRepository templates, IProjectRepository projects, IScheduleRepository schedules, IBoardRepository boards,
    IResourceRepository resources, IExpenseRepository expenses, ICurrentUser user) : IProjectTemplateService
{
    public async Task<IReadOnlyList<TemplateResponse>> ListAsync(CancellationToken ct = default)
        => (await templates.ListAsync(ct)).Select(TemplateResponse.From).ToList();

    public async Task<TemplateResponse> SaveFromProjectAsync(Guid projectId, SaveTemplateRequest request, CancellationToken ct = default)
    {
        var project = await projects.GetByIdAsync(projectId, ct) ?? throw new NotFoundException("Projeto não encontrado.");
        if (!request.IncludeSchedule && !request.IncludeBoard && !request.IncludeExpenses)
            throw new Domain.Common.DomainException("Escolha ao menos um item para salvar no modelo: cronograma, quadro ou despesas.");
        if (await templates.NameExistsAsync(request.Name ?? string.Empty, ct)) throw new ConflictException("Já existe um modelo com este nome.");

        var content = TemplateContent.Capture(
            request.IncludeSchedule ? await schedules.GetTasksAsync(projectId, ct) : [],
            request.IncludeBoard ? await boards.GetColumnsAsync(projectId, ct) : [],
            request.IncludeSchedule ? await resources.ListAsync(projectId, ct) : [],
            request.IncludeExpenses ? await expenses.ListAsync(projectId, ct) : []);

        var template = ProjectTemplate.Create(request.Name ?? string.Empty, request.Description, project, user.Login, content);
        await templates.AddAsync(template, ct);
        await templates.SaveChangesAsync(ct);
        return TemplateResponse.From(template);
    }

    public async Task DeleteAsync(Guid id, CancellationToken ct = default)
    {
        templates.Remove(await templates.GetByIdAsync(id, ct) ?? throw new NotFoundException("Modelo não encontrado."));
        await templates.SaveChangesAsync(ct);
    }

    public async Task<ProjectResponse> CreateProjectAsync(Guid templateId, CreateFromTemplateRequest request, CancellationToken ct = default)
    {
        var template = await templates.GetByIdAsync(templateId, ct) ?? throw new NotFoundException("Modelo não encontrado.");
        var r = request.Project;
        if (r.GroupId is { } g && await projects.GetGroupAsync(g, ct) is null) throw new NotFoundException("Grupo não encontrado.");

        var start = request.StartDate ?? DateOnly.FromDateTime(DateTime.Today);
        var content = template.Content;
        var project = Project.Create(r.Name, r.Type, r.Version, r.Status, r.GroupId, r.PlannedValue, r.ReturnValue,
            r.Repositories is null ? null : CodeRepository.CreateMany(r.Repositories.Select(x => (x.Name, x.Url, x.Branch))));
        // Monta tudo (e valida) antes de gravar qualquer coisa.
        var schedule = Schedule.FromTemplate(project.Id, content.Tasks, start);
        var board = content.Columns.Count > 0 ? Board.FromTemplate(project.Id, content.Columns) : null;
        var newResources = content.Resources.Select(x => Resource.Create(project.Id, x.Name, x.Role, x.HourlyRate)).ToList();
        var newExpenses = content.Expenses.Select(x => ProjectExpense.Create(project.Id, x.Name, x.Nature, x.Behavior, x.UnitValue, x.Quantity, x.Unit,
            start.AddDays(x.DateOffsetDays), ExpenseStatus.Planned, x.Notes, x.IsRecurring, x.Recurrence)).ToList();

        await projects.AddAsync(project, ct);
        await schedules.AddRangeAsync(schedule.Added, ct);
        if (board is not null) await boards.AddRangeAsync(board.Added, ct);
        foreach (var x in newResources) await resources.AddAsync(x, ct);
        foreach (var x in newExpenses) await expenses.AddAsync(x, ct);
        await projects.SaveChangesAsync(ct);

        var names = (await projects.ListGroupsAsync(ct)).ToDictionary(x => x.Id, x => x.Name);
        return ProjectResponse.From(project, names);
    }
}
