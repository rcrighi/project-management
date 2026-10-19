using Kronyx.Application.Attachments;
using Kronyx.Application.Common;
using Kronyx.Application.Notifications;
using Kronyx.Domain.Boards;
using Kronyx.Domain.Notifications;
using Kronyx.Domain.Projects;
using Kronyx.Domain.Resources;
using Kronyx.Domain.Schedules;

namespace Kronyx.Application.Projects;

public class ProjectService(IProjectRepository repository, IScheduleRepository schedules, IBoardRepository boards, IResourceRepository resources, INotificationPublisher notifier, ICurrentUser user, AttachmentCleaner attachmentFiles) : IProjectService
{
    private static readonly int[] PageSizes = [10, 25, 50, 100];

    public async Task<PagedResponse<ProjectResponse>> ListAsync(string? search, Guid? groupId, int page, int pageSize, CancellationToken ct = default)
    {
        page = Math.Max(1, page);
        pageSize = PageSizes.Contains(pageSize) ? pageSize : 10;

        var groups = await repository.ListGroupsAsync(ct);
        IReadOnlyCollection<Guid>? groupIds = null;
        if (groupId is { } id)
        {
            if (groups.All(g => g.Id != id)) throw new NotFoundException("Grupo não encontrado.");
            groupIds = SubtreeIds(groups, id);
        }

        var result = await repository.ListAsync(search?.Trim(), groupIds, page, pageSize, ct);
        var names = groups.ToDictionary(g => g.Id, g => g.Name);
        return new PagedResponse<ProjectResponse>(result.Items.Select(p => ProjectResponse.From(p, names)).ToList(), result.Total, page, pageSize);
    }

    public async Task<ProjectResponse> GetAsync(Guid id, CancellationToken ct = default)
        => await ToResponseAsync(await FindAsync(id, ct), ct);

    public async Task<ProjectResponse> CreateAsync(ProjectRequest request, CancellationToken ct = default)
    {
        await EnsureGroupExistsAsync(request.GroupId, ct);
        var project = Project.Create(request.Name, request.Type, request.Version, request.Status, request.GroupId, request.PlannedValue, request.ReturnValue, ToRepositories(request));
        await repository.AddAsync(project, ct);
        await repository.SaveChangesAsync(ct);
        return await ToResponseAsync(project, ct);
    }

    public async Task<ProjectResponse> UpdateAsync(Guid id, ProjectRequest request, CancellationToken ct = default)
    {
        var project = await FindAsync(id, ct);
        await EnsureGroupExistsAsync(request.GroupId, ct);
        var oldRepos = project.Repositories.Select(r => r.Url).ToList();
        var old = (project.Name, project.Type, project.Version, project.Status, project.GroupId, project.PlannedValue, project.ReturnValue);
        project.Update(request.Name, request.Type, request.Version, request.Status, request.GroupId, request.PlannedValue, request.ReturnValue, ToRepositories(request));
        await repository.SaveChangesAsync(ct);
        await NotifyChangesAsync(project, old, oldRepos, ct);
        return await ToResponseAsync(project, ct);
    }

    public async Task<ProjectResponse> DuplicateAsync(Guid id, DuplicateProjectRequest request, CancellationToken ct = default)
    {
        var source = await FindAsync(id, ct);
        var name = string.IsNullOrWhiteSpace(request.Name) ? CopyName(source.Name) : request.Name;
        // O andamento da cópia começa do zero, então a situação volta a "Planejado".
        var copy = Project.Create(name, source.Type, source.Version, ProjectStatus.Planned, source.GroupId, source.PlannedValue, source.ReturnValue,
            CodeRepository.CreateMany(source.Repositories.Select(r => (r.Name, r.Url, r.Branch))));
        // Valida as regras do cronograma (ex.: deslocamento) antes de gravar qualquer coisa.
        var schedule = Schedule.CopyOf(copy.Id, await schedules.GetTasksAsync(id, ct), request.ShiftDays);

        await repository.AddAsync(copy, ct);
        await schedules.AddRangeAsync(schedule.Added, ct);
        var sourceColumns = await boards.GetColumnsAsync(id, ct);
        if (sourceColumns.Count > 0) await boards.AddRangeAsync(Board.CopyOf(copy.Id, new Board(id, sourceColumns)).Added, ct);
        foreach (var r in await resources.ListAsync(id, ct)) await resources.AddAsync(Resource.Create(copy.Id, r.Name, r.Role, r.HourlyRate), ct);

        await repository.SaveChangesAsync(ct);
        return await ToResponseAsync(copy, ct);
    }

    private static string CopyName(string name)
    {
        const string suffix = " (cópia)";
        return (name.Length + suffix.Length > 200 ? name[..(200 - suffix.Length)] : name) + suffix;
    }

    private static List<CodeRepository>? ToRepositories(ProjectRequest request)
        => request.Repositories is null ? null : CodeRepository.CreateMany(request.Repositories.Select(r => (r.Name, r.Url, r.Branch)));

    private async Task NotifyChangesAsync(Project p, (string Name, ProjectType Type, string Version, ProjectStatus Status, Guid? GroupId, decimal Planned, decimal Return) old, IReadOnlyList<string> oldRepos, CancellationToken ct)
    {
        var general = new List<string>();
        void Diff(string label, string a, string b) { if (a != b) general.Add($"{label}: {(a.Length == 0 ? "(vazio)" : a)} → {(b.Length == 0 ? "(vazio)" : b)}"); }
        Diff("Nome", old.Name, p.Name);
        Diff("Tipo", old.Type.ToString(), p.Type.ToString());
        Diff("Versão", old.Version, p.Version);
        Diff("Situação", old.Status.ToString(), p.Status.ToString());
        if (old.GroupId != p.GroupId)
        {
            var names = (await repository.ListGroupsAsync(ct)).ToDictionary(g => g.Id, g => g.Name);
            string Name(Guid? id) => id is { } g && names.TryGetValue(g, out var n) ? n : "(sem grupo)";
            general.Add($"Grupo: {Name(old.GroupId)} → {Name(p.GroupId)}");
        }
        var newRepos = p.Repositories.Select(r => r.Url).ToList();
        foreach (var added in newRepos.Except(oldRepos, StringComparer.OrdinalIgnoreCase)) general.Add($"Repositório adicionado: {added}");
        foreach (var removed in oldRepos.Except(newRepos, StringComparer.OrdinalIgnoreCase)) general.Add($"Repositório removido: {removed}");
        if (general.Count > 0) notifier.Publish(NotificationEvents.Of(p.Id, NotificationCategory.Project, "Cadastro do projeto alterado", user.Login, general.ToArray()));

        var money = new List<string>();
        static string M(decimal v) => v.ToString("C2", System.Globalization.CultureInfo.GetCultureInfo("pt-BR"));
        if (old.Planned != p.PlannedValue) money.Add($"Valor planejado: {M(old.Planned)} → {M(p.PlannedValue)}");
        if (old.Return != p.ReturnValue) money.Add($"Valor de retorno: {M(old.Return)} → {M(p.ReturnValue)}");
        if (money.Count > 0) notifier.Publish(NotificationEvents.Of(p.Id, NotificationCategory.Financial, "Valores do projeto alterados", user.Login, money.ToArray()));
    }

    public async Task<ProjectResponse> MoveAsync(Guid id, MoveProjectRequest request, CancellationToken ct = default)
    {
        var project = await FindAsync(id, ct);
        await EnsureGroupExistsAsync(request.GroupId, ct);
        project.MoveToGroup(request.GroupId);
        await repository.SaveChangesAsync(ct);
        return await ToResponseAsync(project, ct);
    }

    public async Task DeleteAsync(Guid id, CancellationToken ct = default)
    {
        var project = await FindAsync(id, ct);
        var files = await attachmentFiles.OfProjectAsync(id, ct); // os anexos saem do banco em cascata; os arquivos precisam ser apagados à parte
        repository.Remove(project);
        await repository.SaveChangesAsync(ct);
        attachmentFiles.Discard(files);
    }

    public async Task<IReadOnlyList<ProjectGroupResponse>> ListGroupsAsync(CancellationToken ct = default)
        => (await repository.ListGroupsAsync(ct)).Select(ProjectGroupResponse.From).ToList();

    public async Task<ProjectGroupResponse> CreateGroupAsync(ProjectGroupRequest request, CancellationToken ct = default)
    {
        var groups = await repository.ListGroupsAsync(ct);
        if (request.ParentId is { } parent && groups.All(g => g.Id != parent))
            throw new NotFoundException("Grupo superior não encontrado.");
        if (groups.Any(g => g.ParentId == request.ParentId && string.Equals(g.Name, request.Name?.Trim(), StringComparison.OrdinalIgnoreCase)))
            throw new ConflictException("Já existe um grupo com este nome neste nível.");

        var group = ProjectGroup.Create(request.Name, request.ParentId);
        await repository.AddGroupAsync(group, ct);
        await repository.SaveChangesAsync(ct);
        return ProjectGroupResponse.From(group);
    }

    public async Task DeleteGroupAsync(Guid id, CancellationToken ct = default)
    {
        var group = await repository.GetGroupAsync(id, ct) ?? throw new NotFoundException("Grupo não encontrado.");
        var subgroups = (await repository.ListGroupsAsync(ct)).Count(g => g.ParentId == id);
        var projects = (await repository.ListAsync(null, [id], 1, 1, ct)).Total;
        if (subgroups > 0 || projects > 0)
        {
            var parts = new List<string>();
            if (projects > 0) parts.Add(projects == 1 ? "1 projeto" : $"{projects} projetos");
            if (subgroups > 0) parts.Add(subgroups == 1 ? "1 subgrupo" : $"{subgroups} subgrupos");
            throw new ConflictException($"O grupo \"{group.Name}\" não está vazio: contém {string.Join(" e ", parts)}. Mova ou exclua o conteúdo antes de excluir o grupo.");
        }
        repository.RemoveGroup(group);
        await repository.SaveChangesAsync(ct);
    }

    private async Task<Project> FindAsync(Guid id, CancellationToken ct)
        => await repository.GetByIdAsync(id, ct) ?? throw new NotFoundException("Projeto não encontrado.");

    private async Task EnsureGroupExistsAsync(Guid? groupId, CancellationToken ct)
    {
        if (groupId is { } id && await repository.GetGroupAsync(id, ct) is null)
            throw new NotFoundException("Grupo não encontrado.");
    }

    private async Task<ProjectResponse> ToResponseAsync(Project project, CancellationToken ct)
    {
        var names = (await repository.ListGroupsAsync(ct)).ToDictionary(g => g.Id, g => g.Name);
        return ProjectResponse.From(project, names);
    }

    /// <summary>O grupo e todos os seus descendentes.</summary>
    private static List<Guid> SubtreeIds(IReadOnlyList<ProjectGroup> groups, Guid rootId)
    {
        var ids = new List<Guid> { rootId };
        for (var i = 0; i < ids.Count; i++)
            ids.AddRange(groups.Where(g => g.ParentId == ids[i]).Select(g => g.Id));
        return ids;
    }
}
