using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using Kronyx.Application.Projects;
using Kronyx.Domain.Projects;

namespace Kronyx.Tests.Api;

public class ProjectsApiTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private static readonly JsonSerializerOptions J = new(JsonSerializerDefaults.Web) { Converters = { new JsonStringEnumConverter() } };
    private readonly HttpClient _client = factory.CreateAuthenticatedClient();

    private static ProjectRequest Req(string name, Guid? group = null, string version = "1.0")
        => new(name, ProjectType.Web, version, ProjectStatus.InProgress, group);

    private async Task<Guid> CreateGroupAsync(string name, Guid? parent = null)
    {
        var r = await _client.PostAsJsonAsync("/api/project-groups", new ProjectGroupRequest(name, parent), J);
        Assert.Equal(HttpStatusCode.Created, r.StatusCode);
        return (await r.Content.ReadFromJsonAsync<ProjectGroupResponse>(J))!.Id;
    }

    private Task<PagedResponse<ProjectResponse>?> ListAsync(string query)
        => _client.GetFromJsonAsync<PagedResponse<ProjectResponse>>($"/api/projects?{query}", J);

    [Fact]
    public async Task Endpoints_RequireToken()
    {
        var anon = factory.CreateClient();
        Assert.Equal(HttpStatusCode.Unauthorized, (await anon.GetAsync("/api/projects")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await anon.GetAsync("/api/project-groups")).StatusCode);
    }

    [Fact]
    public async Task Crud_FullFlow()
    {
        var create = await _client.PostAsJsonAsync("/api/projects", Req("Crud Alpha"), J);
        Assert.Equal(HttpStatusCode.Created, create.StatusCode);
        var created = (await create.Content.ReadFromJsonAsync<ProjectResponse>(J))!;

        var put = await _client.PutAsJsonAsync($"/api/projects/{created.Id}", new ProjectRequest("Crud Beta", ProjectType.Api, "2.0", ProjectStatus.Completed, null), J);
        var updated = (await put.Content.ReadFromJsonAsync<ProjectResponse>(J))!;
        Assert.Equal(("Crud Beta", ProjectType.Api, "2.0", ProjectStatus.Completed), (updated.Name, updated.Type, updated.Version, updated.Status));

        Assert.Equal(HttpStatusCode.NoContent, (await _client.DeleteAsync($"/api/projects/{created.Id}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await _client.GetAsync($"/api/projects/{created.Id}")).StatusCode);
    }

    [Fact]
    public async Task Create_Validation()
    {
        Assert.Equal(HttpStatusCode.BadRequest, (await _client.PostAsJsonAsync("/api/projects", Req(" "), J)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await _client.PostAsJsonAsync("/api/projects", Req("X", Guid.NewGuid()), J)).StatusCode);
    }

    [Fact]
    public async Task List_SearchesByNameOrVersion_AndPaginates()
    {
        for (var i = 1; i <= 12; i++)
            await _client.PostAsJsonAsync("/api/projects", Req($"Pag {i:00}", null, i == 7 ? "9.9.9" : "1.0"), J);

        var first = (await ListAsync("search=pag&page=1&pageSize=10"))!;
        Assert.Equal(12, first.Total);
        Assert.Equal(10, first.Items.Count);
        Assert.Equal("Pag 01", first.Items[0].Name);

        var second = (await ListAsync("search=PAG&page=2&pageSize=10"))!;
        Assert.Equal(2, second.Items.Count);

        var byVersion = (await ListAsync("search=9.9.9"))!;
        Assert.Equal("Pag 07", Assert.Single(byVersion.Items).Name);

        var invalidSize = (await ListAsync("search=pag&pageSize=7"))!;
        Assert.Equal(10, invalidSize.PageSize);
    }

    [Fact]
    public async Task Groups_FilterIncludesDescendants_AndMoveWorks()
    {
        var parent = await CreateGroupAsync("Plataforma");
        var child = await CreateGroupAsync("Plataforma API", parent);
        var other = await CreateGroupAsync("Outro");
        var inParent = (await (await _client.PostAsJsonAsync("/api/projects", Req("Gp Pai", parent), J)).Content.ReadFromJsonAsync<ProjectResponse>(J))!;
        await _client.PostAsJsonAsync("/api/projects", Req("Gp Filho", child), J);
        await _client.PostAsJsonAsync("/api/projects", Req("Gp Outro", other), J);

        var names = (await ListAsync($"groupId={parent}"))!.Items.Select(p => p.Name).ToList();
        Assert.Equal(new[] { "Gp Filho", "Gp Pai" }, names);
        Assert.Equal("Plataforma", (await ListAsync($"groupId={parent}"))!.Items.First(p => p.Name == "Gp Pai").GroupName);

        var move = await _client.PutAsJsonAsync($"/api/projects/{inParent.Id}/group", new MoveProjectRequest(other), J);
        Assert.Equal(other, (await move.Content.ReadFromJsonAsync<ProjectResponse>(J))!.GroupId);
        Assert.Equal(2, (await ListAsync($"groupId={other}"))!.Total);

        Assert.Equal(HttpStatusCode.NotFound, (await _client.GetAsync($"/api/projects?groupId={Guid.NewGuid()}")).StatusCode);
    }

    [Fact]
    public async Task Groups_RejectDuplicatesAndUnknownParent()
    {
        await CreateGroupAsync("Duplicado");
        Assert.Equal(HttpStatusCode.Conflict, (await _client.PostAsJsonAsync("/api/project-groups", new ProjectGroupRequest("duplicado", null), J)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await _client.PostAsJsonAsync("/api/project-groups", new ProjectGroupRequest("Filho", Guid.NewGuid()), J)).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await _client.PostAsJsonAsync("/api/project-groups", new ProjectGroupRequest(" ", null), J)).StatusCode);
    }

    [Fact]
    public async Task DeleteGroup_RemovesEmptyGroups()
    {
        var g = await CreateGroupAsync("Vazio " + Guid.NewGuid().ToString("N")[..5]);
        Assert.Equal(HttpStatusCode.NoContent, (await _client.DeleteAsync($"/api/project-groups/{g}")).StatusCode);
        var groups = await _client.GetFromJsonAsync<List<ProjectGroupResponse>>("/api/project-groups", J);
        Assert.DoesNotContain(groups!, x => x.Id == g);
        Assert.Equal(HttpStatusCode.NotFound, (await _client.DeleteAsync($"/api/project-groups/{g}")).StatusCode);
    }

    [Fact]
    public async Task DeleteGroup_IsBlockedWhileItHasProjectsOrSubgroups_AndNothingIsLost()
    {
        var withProject = await CreateGroupAsync("Com projeto " + Guid.NewGuid().ToString("N")[..5]);
        var project = await (await _client.PostAsJsonAsync("/api/projects", Req("Preso no grupo", withProject), J)).Content.ReadFromJsonAsync<ProjectResponse>(J);
        var blocked = await _client.DeleteAsync($"/api/project-groups/{withProject}");
        Assert.Equal(HttpStatusCode.Conflict, blocked.StatusCode);
        Assert.Contains("1 projeto", await blocked.Content.ReadAsStringAsync());

        var parent = await CreateGroupAsync("Pai " + Guid.NewGuid().ToString("N")[..5]);
        await CreateGroupAsync("Filho", parent);
        var blockedParent = await _client.DeleteAsync($"/api/project-groups/{parent}");
        Assert.Equal(HttpStatusCode.Conflict, blockedParent.StatusCode);
        Assert.Contains("1 subgrupo", await blockedParent.Content.ReadAsStringAsync());

        // Esvaziado o grupo, a exclusão passa e o projeto continua existindo (sem grupo).
        await _client.PutAsJsonAsync($"/api/projects/{project!.Id}/group", new MoveProjectRequest(null), J);
        Assert.Equal(HttpStatusCode.NoContent, (await _client.DeleteAsync($"/api/project-groups/{withProject}")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await _client.GetAsync($"/api/projects/{project.Id}")).StatusCode);
    }

    [Fact]
    public async Task DeleteGroup_RequiresToken()
        => Assert.Equal(HttpStatusCode.Unauthorized, (await factory.CreateClient().DeleteAsync($"/api/project-groups/{Guid.NewGuid()}")).StatusCode);

    [Fact]
    public async Task Repositories_AreSaved_Replaced_KeptWhenOmitted_AndValidated()
    {
        var repos = new List<CodeRepositoryRequest> { new(null, "https://github.com/acme/portal.git", "main"), new("API", "git@gitlab.com:acme/api.git", null) };
        var create = await _client.PostAsJsonAsync("/api/projects", new ProjectRequest("Com repos", ProjectType.Web, "1.0", ProjectStatus.Planned, null, Repositories: repos), J);
        Assert.Equal(HttpStatusCode.Created, create.StatusCode);
        var created = (await create.Content.ReadFromJsonAsync<ProjectResponse>(J))!;
        Assert.Equal(["portal", "API"], created.Repositories.Select(r => r.Name));
        Assert.Equal([RepositoryProvider.GitHub, RepositoryProvider.GitLab], created.Repositories.Select(r => r.Provider));

        var kept = await (await _client.PutAsJsonAsync($"/api/projects/{created.Id}", new ProjectRequest("Com repos 2", ProjectType.Web, "1.0", ProjectStatus.Planned, null), J)).Content.ReadFromJsonAsync<ProjectResponse>(J);
        Assert.Equal(2, kept!.Repositories.Count);

        var replaced = await (await _client.PutAsJsonAsync($"/api/projects/{created.Id}", new ProjectRequest("Com repos 2", ProjectType.Web, "1.0", ProjectStatus.Planned, null, Repositories: [repos[0]]), J)).Content.ReadFromJsonAsync<ProjectResponse>(J);
        Assert.Single(replaced!.Repositories);
        Assert.Single((await _client.GetFromJsonAsync<ProjectResponse>($"/api/projects/{created.Id}", J))!.Repositories);

        var bad = await _client.PutAsJsonAsync($"/api/projects/{created.Id}", new ProjectRequest("X", ProjectType.Web, "1.0", ProjectStatus.Planned, null, Repositories: [new(null, "não é url", null)]), J);
        Assert.Equal(HttpStatusCode.BadRequest, bad.StatusCode);
    }

    [Fact]
    public async Task Duplicate_CopiesProjectScheduleAndResources_WithShiftedDates()
    {
        var group = await CreateGroupAsync("Grupo da cópia");
        var src = (await (await _client.PostAsJsonAsync("/api/projects", new ProjectRequest("Original", ProjectType.Api, "3.1", ProjectStatus.InProgress, group, 5000, 9000, [new("api", "https://github.com/acme/api", "main")]), J)).Content.ReadFromJsonAsync<ProjectResponse>(J))!;
        await _client.PostAsJsonAsync($"/api/projects/{src.Id}/resources", new Kronyx.Application.Resources.ResourceRequest("Ana", "Dev", 100), J);
        var first = (await (await _client.PostAsJsonAsync($"/api/projects/{src.Id}/schedule/tasks", new Kronyx.Application.Schedules.AddTaskRequest("Etapa 1", null, 3), J)).Content.ReadFromJsonAsync<Kronyx.Application.Schedules.ScheduleResponse>(J))!;
        var second = (await (await _client.PostAsJsonAsync($"/api/projects/{src.Id}/schedule/tasks", new Kronyx.Application.Schedules.AddTaskRequest("Etapa 2", first.Tasks[0].Id, 2), J)).Content.ReadFromJsonAsync<Kronyx.Application.Schedules.ScheduleResponse>(J))!;
        var original = (await _client.GetFromJsonAsync<Kronyx.Application.Schedules.ScheduleResponse>($"/api/projects/{src.Id}/schedule", J))!;

        var r = await _client.PostAsJsonAsync($"/api/projects/{src.Id}/duplicate", new DuplicateProjectRequest(null, 14), J);
        Assert.Equal(HttpStatusCode.Created, r.StatusCode);
        var copy = (await r.Content.ReadFromJsonAsync<ProjectResponse>(J))!;

        Assert.NotEqual(src.Id, copy.Id);
        Assert.Equal(("Original (cópia)", ProjectType.Api, "3.1", ProjectStatus.Planned, group, 5000m, 9000m), (copy.Name, copy.Type, copy.Version, copy.Status, copy.GroupId, copy.PlannedValue, copy.ReturnValue));
        Assert.Equal("https://github.com/acme/api", Assert.Single(copy.Repositories).Url);

        var schedule = (await _client.GetFromJsonAsync<Kronyx.Application.Schedules.ScheduleResponse>($"/api/projects/{copy.Id}/schedule", J))!;
        Assert.Equal(["Etapa 1", "Etapa 2"], schedule.Tasks.Select(t => t.Name));
        Assert.Equal(original.Tasks.Select(t => t.Id).Intersect(schedule.Tasks.Select(t => t.Id)), []);
        Assert.Equal(original.Tasks[0].PlannedStart.AddDays(14), schedule.Tasks[0].PlannedStart);
        var resources = await _client.GetFromJsonAsync<JsonElement>($"/api/projects/{copy.Id}/resources", J);
        Assert.Equal("Ana", resources[0].GetProperty("name").GetString());

        // O original não muda.
        var again = (await _client.GetFromJsonAsync<Kronyx.Application.Schedules.ScheduleResponse>($"/api/projects/{src.Id}/schedule", J))!;
        Assert.Equal(original.Tasks.Select(t => t.Start), again.Tasks.Select(t => t.Start));
    }

    [Fact]
    public async Task Duplicate_UsesGivenName_AndRejectsInvalidInput()
    {
        var src = (await (await _client.PostAsJsonAsync("/api/projects", Req("Base"), J)).Content.ReadFromJsonAsync<ProjectResponse>(J))!;
        var named = await _client.PostAsJsonAsync($"/api/projects/{src.Id}/duplicate", new DuplicateProjectRequest("Novo nome"), J);
        Assert.Equal("Novo nome", (await named.Content.ReadFromJsonAsync<ProjectResponse>(J))!.Name);

        Assert.Equal(HttpStatusCode.BadRequest, (await _client.PostAsJsonAsync($"/api/projects/{src.Id}/duplicate", new DuplicateProjectRequest(null, 99999), J)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await _client.PostAsJsonAsync($"/api/projects/{Guid.NewGuid()}/duplicate", new DuplicateProjectRequest(), J)).StatusCode);
    }
}
