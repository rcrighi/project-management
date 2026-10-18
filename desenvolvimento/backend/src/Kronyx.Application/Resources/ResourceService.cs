using Kronyx.Application.Common;
using Kronyx.Application.Notifications;
using Kronyx.Domain.Calendars;
using Kronyx.Domain.Notifications;
using Kronyx.Domain.Expenses;
using Kronyx.Domain.Projects;
using Kronyx.Domain.Resources;
using Kronyx.Domain.Schedules;

namespace Kronyx.Application.Resources;

public class ResourceService(IResourceRepository repository, IScheduleRepository schedules, IProjectRepository projects, IExpenseRepository expenses, ICalendarRepository calendars, INotificationPublisher notifier, ICurrentUser user) : IResourceService
{
    public const decimal HoursPerDay = 8m;

    public async Task<ResourceResponse> CreateAsync(Guid projectId, ResourceRequest request, CancellationToken ct = default)
    {
        await EnsureProjectAsync(projectId, ct);
        var resource = Resource.Create(projectId, request.Name, request.Role, request.HourlyRate);
        await EnsureNameFreeAsync(projectId, resource.Name, null, ct);
        await repository.AddAsync(resource, ct);
        await repository.SaveChangesAsync(ct);
        notifier.Publish(NotificationEvents.Of(projectId, NotificationCategory.Resources, $"Novo recurso: {resource.Name}", user.Login,
            $"{resource.Name}{(resource.Role.Length > 0 ? $" ({resource.Role})" : "")} · {M(resource.HourlyRate)}/h"));
        return ResourceResponse.From(resource);
    }

    public async Task<ResourceResponse> GetAsync(Guid projectId, Guid id, CancellationToken ct = default)
        => ResourceResponse.From(await FindAsync(projectId, id, ct));

    public async Task<IReadOnlyList<ResourceResponse>> ListAsync(Guid projectId, CancellationToken ct = default)
    {
        await EnsureProjectAsync(projectId, ct);
        // Recursos citados no cronograma e ainda sem cadastro são criados aqui (cobre tarefas anteriores ao cadastro).
        var tasks = await schedules.GetTasksAsync(projectId, ct);
        await EnsureRegisteredAsync(projectId, tasks.SelectMany(t => SplitNames(t.ResourceNames)), ct);
        return (await repository.ListAsync(projectId, ct)).Select(ResourceResponse.From).ToList();
    }

    public async Task EnsureRegisteredAsync(Guid projectId, IEnumerable<string> names, CancellationToken ct = default)
    {
        var known = (await repository.ListAsync(projectId, ct)).Select(r => r.Name).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var created = false;
        foreach (var name in names.Select(n => n.Trim()).Where(n => n.Length > 0))
        {
            if (known.Contains(name)) continue;
            Resource resource;
            try { resource = Resource.Create(projectId, name, null, 0); }
            catch (Kronyx.Domain.Common.DomainException) { continue; } // ex.: nome longo demais
            await repository.AddAsync(resource, ct);
            known.Add(resource.Name);
            created = true;
        }
        if (created) await repository.SaveChangesAsync(ct);
    }

    /// <summary>Renomear o recurso acompanha o nome nas tarefas do projeto, para o vínculo não se perder.</summary>
    public async Task<ResourceResponse> UpdateAsync(Guid projectId, Guid id, ResourceRequest request, CancellationToken ct = default)
    {
        var resource = await FindAsync(projectId, id, ct);
        var oldName = resource.Name;
        var oldRole = resource.Role;
        var oldRate = resource.HourlyRate;
        resource.Update(request.Name, request.Role, request.HourlyRate);
        await EnsureNameFreeAsync(projectId, resource.Name, id, ct);
        if (!string.Equals(oldName, resource.Name, StringComparison.Ordinal))
            foreach (var task in await schedules.GetTasksAsync(projectId, ct)) task.ReplaceResourceName(oldName, resource.Name);
        await repository.SaveChangesAsync(ct);
        var changes = new List<string>();
        if (oldName != resource.Name) changes.Add($"nome {oldName} → {resource.Name}");
        if (oldRole != resource.Role) changes.Add($"função {(oldRole.Length == 0 ? "(vazio)" : oldRole)} → {(resource.Role.Length == 0 ? "(vazio)" : resource.Role)}");
        if (oldRate != resource.HourlyRate) changes.Add($"valor/hora {M(oldRate)} → {M(resource.HourlyRate)}");
        if (changes.Count > 0)
        {
            notifier.Publish(NotificationEvents.Of(projectId, NotificationCategory.Resources, $"Recurso alterado: {resource.Name}", user.Login, $"{resource.Name}: {string.Join("; ", changes)}"));
            if (oldRate != resource.HourlyRate)
                notifier.Publish(NotificationEvents.Of(projectId, NotificationCategory.Financial, $"Valor por hora alterado: {resource.Name}", user.Login,
                    $"{resource.Name}: {M(oldRate)}/h → {M(resource.HourlyRate)}/h (o custo estimado do projeto muda)"));
        }
        return ResourceResponse.From(resource);
    }

    /// <summary>Excluir o recurso também o retira das tarefas do projeto.</summary>
    public async Task DeleteAsync(Guid projectId, Guid id, CancellationToken ct = default)
    {
        var resource = await FindAsync(projectId, id, ct);
        foreach (var task in await schedules.GetTasksAsync(projectId, ct)) task.ReplaceResourceName(resource.Name, null);
        if (await calendars.GetByResourceAsync(projectId, id, ct) is { } own)
        {
            await calendars.RemoveEventsOfAsync(own.Id, ct);
            calendars.Remove(own);
        }
        repository.Remove(resource);
        await repository.SaveChangesAsync(ct);
        notifier.Publish(NotificationEvents.Of(projectId, NotificationCategory.Resources, $"Recurso excluído: {resource.Name}", user.Login,
            $"{resource.Name} foi excluído e retirado das tarefas do projeto"));
    }

    private static string M(decimal v) => v.ToString("C2", System.Globalization.CultureInfo.GetCultureInfo("pt-BR"));

    public async Task<ProjectCostResponse> GetProjectCostAsync(Guid projectId, CancellationToken ct = default)
    {
        var project = await projects.GetByIdAsync(projectId, ct) ?? throw new NotFoundException("Projeto não encontrado.");
        var schedule = new Schedule(projectId, await schedules.GetTasksAsync(projectId, ct));
        var catalog = (await repository.ListAsync(projectId, ct)).ToDictionary(r => r.Name, StringComparer.OrdinalIgnoreCase);

        var taskCosts = new List<TaskCostResponse>();
        var perResource = new Dictionary<Guid, (Resource Resource, decimal Hours, decimal Done)>();
        var unregistered = new SortedSet<string>(StringComparer.OrdinalIgnoreCase);

        for (var i = 0; i < schedule.Tasks.Count; i++)
        {
            var task = schedule.Tasks[i];
            if (schedule.IsSummary(i)) continue; // resumos apenas agregam as subtarefas
            var hours = task.DurationDays * HoursPerDay;
            decimal cost = 0, taskHours = 0;
            foreach (var name in SplitNames(task.ResourceNames))
            {
                if (!catalog.TryGetValue(name, out var resource)) { unregistered.Add(name); continue; }
                cost += resource.HourlyRate * hours;
                taskHours += hours;
                var prev = perResource.GetValueOrDefault(resource.Id);
                perResource[resource.Id] = (resource, prev.Hours + hours, prev.Done + hours * resource.HourlyRate * task.PercentComplete / 100m);
            }
            if (cost > 0 || taskHours > 0) taskCosts.Add(new TaskCostResponse(task.Id, taskHours, cost, Math.Round(cost * task.PercentComplete / 100m, 2)));
        }

        var resources = perResource.Values
            .Select(x => new ResourceCostResponse(x.Resource.Id, x.Resource.Name, x.Resource.HourlyRate, x.Hours, x.Hours * x.Resource.HourlyRate, Math.Round(x.Done, 2)))
            .OrderByDescending(x => x.Cost).ThenBy(x => x.Name).ToList();
        var extra = await expenses.ListAsync(projectId, ct);
        decimal Of(Func<ProjectExpense, bool> where) => extra.Where(where).Sum(e => e.Total);
        var labor = resources.Sum(r => r.Cost);
        var other = Of(_ => true);
        var incurred = Of(e => e.Status == ExpenseStatus.Incurred);
        return new ProjectCostResponse(labor + other, resources.Sum(r => r.Hours), resources.Sum(r => r.ExecutedCost) + incurred,
            labor, other, incurred, Of(e => e.Nature == ExpenseNature.Capex), Of(e => e.Nature == ExpenseNature.Opex),
            Of(e => e.Behavior == ExpenseBehavior.Fixed), Of(e => e.Behavior == ExpenseBehavior.Variable), Math.Round(extra.Sum(e => e.MonthlyEquivalent), 2),
            project.PlannedValue, project.ReturnValue, taskCosts, resources, unregistered.ToList(),
            extra.Select(e => new ExpenseCostItem(e.Id, e.Name, e.Nature.ToString(), e.Behavior.ToString(), e.Date, e.Status == ExpenseStatus.Incurred, e.Total, e.Recurrence?.ToString(), e.MonthlyEquivalent)).ToList());
    }

    private static IEnumerable<string> SplitNames(string names)
        => names.Split([',', ';'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).Distinct(StringComparer.OrdinalIgnoreCase);

    private async Task EnsureProjectAsync(Guid projectId, CancellationToken ct)
    {
        if (await projects.GetByIdAsync(projectId, ct) is null) throw new NotFoundException("Projeto não encontrado.");
    }

    private async Task EnsureNameFreeAsync(Guid projectId, string name, Guid? ownId, CancellationToken ct)
    {
        var existing = await repository.GetByNameAsync(projectId, name, ct);
        if (existing is not null && existing.Id != ownId) throw new ConflictException("Já existe um recurso com este nome neste projeto.");
    }

    private async Task<Resource> FindAsync(Guid projectId, Guid id, CancellationToken ct)
        => await repository.GetByIdAsync(projectId, id, ct) ?? throw new NotFoundException("Recurso não encontrado.");
}
