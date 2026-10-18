using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using Kronyx.Application.Expenses;
using Kronyx.Application.Projects;
using Kronyx.Application.Resources;
using Kronyx.Application.Schedules;
using Kronyx.Application.Templates;
using Kronyx.Domain.Expenses;
using Kronyx.Domain.Projects;
using Kronyx.Domain.Schedules;

namespace Kronyx.Tests.Api;

public class ProjectTemplatesApiTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private static readonly JsonSerializerOptions J = new(JsonSerializerDefaults.Web) { Converters = { new JsonStringEnumConverter() } };
    private readonly HttpClient _client = factory.CreateAuthenticatedClient();

    private async Task<ProjectResponse> NewProjectAsync(string name)
        => (await (await _client.PostAsJsonAsync("/api/projects", new ProjectRequest(name, ProjectType.Api, "2.0", ProjectStatus.InProgress, null, 1000, 5000), J)).Content.ReadFromJsonAsync<ProjectResponse>(J))!;

    private async Task<ScheduleResponse> AddTaskAsync(Guid project, string name, Guid? after, int days)
        => (await (await _client.PostAsJsonAsync($"/api/projects/{project}/schedule/tasks", new AddTaskRequest(name, after, days), J)).Content.ReadFromJsonAsync<ScheduleResponse>(J))!;

    [Fact]
    public async Task Endpoints_RequireToken()
        => Assert.Equal(HttpStatusCode.Unauthorized, (await factory.CreateClient().GetAsync("/api/project-templates")).StatusCode);

    [Fact]
    public async Task SaveAndApply_RoundTripsScheduleResourcesAndExpenses_WithFreshProgress()
    {
        var src = await NewProjectAsync("Origem " + Guid.NewGuid().ToString("N")[..5]);
        await _client.PostAsJsonAsync($"/api/projects/{src.Id}/resources", new ResourceRequest("Ana", "Dev", 100), J);
        var s1 = await AddTaskAsync(src.Id, "Análise", null, 3);
        var s2 = await AddTaskAsync(src.Id, "Construção", s1.Tasks[0].Id, 5);
        var linked = s2.Tasks[1];
        await _client.PutAsJsonAsync($"/api/projects/{src.Id}/schedule/tasks/{linked.Id}",
            new UpdateTaskRequest(linked.Name, linked.DurationDays, linked.PlannedStart, 0, null, null, [new DependencyRequest(s1.Tasks[0].Id, DependencyType.FS, 0)]), J);
        await _client.PostAsJsonAsync($"/api/projects/{src.Id}/expenses",
            new ExpenseRequest("Licença", ExpenseNature.Opex, ExpenseBehavior.Fixed, 300, 1, null, new DateOnly(2030, 1, 10), ExpenseStatus.Incurred, null), J);

        var name = "Modelo " + Guid.NewGuid().ToString("N")[..5];
        var save = await _client.PostAsJsonAsync($"/api/projects/{src.Id}/template", new SaveTemplateRequest(name, "Descrição"), J);
        Assert.Equal(HttpStatusCode.Created, save.StatusCode);
        var template = (await save.Content.ReadFromJsonAsync<TemplateResponse>(J))!;
        Assert.Equal((2, 1, 1), (template.TaskCount, template.ExpenseCount, template.ResourceCount));
        Assert.Equal(("Descrição", ProjectType.Api, 1000m), (template.Description, template.Type, template.PlannedValue));

        var list = await _client.GetFromJsonAsync<List<TemplateResponse>>("/api/project-templates", J);
        Assert.Contains(list!, t => t.Id == template.Id);

        var start = new DateOnly(2031, 3, 3); // segunda-feira
        var create = await _client.PostAsJsonAsync($"/api/project-templates/{template.Id}/projects",
            new CreateFromTemplateRequest(new ProjectRequest("Novo a partir do modelo", ProjectType.Web, "1.0", ProjectStatus.Planned, null), start), J);
        Assert.Equal(HttpStatusCode.Created, create.StatusCode);
        var project = (await create.Content.ReadFromJsonAsync<ProjectResponse>(J))!;
        Assert.Equal(("Novo a partir do modelo", ProjectType.Web), (project.Name, project.Type));

        var schedule = (await _client.GetFromJsonAsync<ScheduleResponse>($"/api/projects/{project.Id}/schedule", J))!;
        Assert.Equal(["Análise", "Construção"], schedule.Tasks.Select(t => t.Name));
        Assert.Equal(start, schedule.Tasks[0].Start);
        Assert.Equal(1, Assert.Single(schedule.Tasks[1].Predecessors).RowNumber);
        Assert.All(schedule.Tasks, t => Assert.Equal(0, t.PercentComplete));

        var resources = await _client.GetFromJsonAsync<JsonElement>($"/api/projects/{project.Id}/resources", J);
        Assert.Equal("Ana", resources[0].GetProperty("name").GetString());
        var exp = (await _client.GetFromJsonAsync<ExpensesResponse>($"/api/projects/{project.Id}/expenses", J))!;
        var expense = Assert.Single(exp.Items);
        Assert.Equal((ExpenseStatus.Planned, "Licença"), (expense.Status, expense.Name));
    }

    [Fact]
    public async Task Save_CanLeaveItemsOut_AndRequiresAtLeastOne()
    {
        var src = await NewProjectAsync("Parcial " + Guid.NewGuid().ToString("N")[..5]);
        await AddTaskAsync(src.Id, "T1", null, 2);
        var t = (await (await _client.PostAsJsonAsync($"/api/projects/{src.Id}/template", new SaveTemplateRequest("Só quadro " + Guid.NewGuid().ToString("N")[..5], null, false, true, false), J))
            .Content.ReadFromJsonAsync<TemplateResponse>(J))!;
        Assert.Equal(0, t.TaskCount);

        Assert.Equal(HttpStatusCode.BadRequest, (await _client.PostAsJsonAsync($"/api/projects/{src.Id}/template", new SaveTemplateRequest("Nada", null, false, false, false), J)).StatusCode);
    }

    [Fact]
    public async Task Save_RejectsDuplicateNameBlankNameAndUnknownProject()
    {
        var src = await NewProjectAsync("Dup " + Guid.NewGuid().ToString("N")[..5]);
        var name = "Único " + Guid.NewGuid().ToString("N")[..5];
        Assert.Equal(HttpStatusCode.Created, (await _client.PostAsJsonAsync($"/api/projects/{src.Id}/template", new SaveTemplateRequest(name, null), J)).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await _client.PostAsJsonAsync($"/api/projects/{src.Id}/template", new SaveTemplateRequest(name.ToUpper(), null), J)).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await _client.PostAsJsonAsync($"/api/projects/{src.Id}/template", new SaveTemplateRequest(" ", null), J)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await _client.PostAsJsonAsync($"/api/projects/{Guid.NewGuid()}/template", new SaveTemplateRequest("X", null), J)).StatusCode);
    }

    [Fact]
    public async Task Delete_RemovesTemplate_AndKeepsProjectsCreatedFromIt()
    {
        var src = await NewProjectAsync("Del " + Guid.NewGuid().ToString("N")[..5]);
        var t = (await (await _client.PostAsJsonAsync($"/api/projects/{src.Id}/template", new SaveTemplateRequest("Apagar " + Guid.NewGuid().ToString("N")[..5], null), J)).Content.ReadFromJsonAsync<TemplateResponse>(J))!;
        var child = (await (await _client.PostAsJsonAsync($"/api/project-templates/{t.Id}/projects", new CreateFromTemplateRequest(new ProjectRequest("Filho", ProjectType.Web, "1", ProjectStatus.Planned, null)), J)).Content.ReadFromJsonAsync<ProjectResponse>(J))!;

        Assert.Equal(HttpStatusCode.NoContent, (await _client.DeleteAsync($"/api/project-templates/{t.Id}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await _client.DeleteAsync($"/api/project-templates/{t.Id}")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await _client.GetAsync($"/api/projects/{child.Id}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await _client.PostAsJsonAsync($"/api/project-templates/{t.Id}/projects", new CreateFromTemplateRequest(new ProjectRequest("Y", ProjectType.Web, "1", ProjectStatus.Planned, null)), J)).StatusCode);
    }

    [Fact]
    public async Task CreateProject_ValidatesRequestAndGroup()
    {
        var src = await NewProjectAsync("Val " + Guid.NewGuid().ToString("N")[..5]);
        var t = (await (await _client.PostAsJsonAsync($"/api/projects/{src.Id}/template", new SaveTemplateRequest("Val " + Guid.NewGuid().ToString("N")[..5], null), J)).Content.ReadFromJsonAsync<TemplateResponse>(J))!;
        Assert.Equal(HttpStatusCode.BadRequest, (await _client.PostAsJsonAsync($"/api/project-templates/{t.Id}/projects", new CreateFromTemplateRequest(new ProjectRequest(" ", ProjectType.Web, "1", ProjectStatus.Planned, null)), J)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await _client.PostAsJsonAsync($"/api/project-templates/{t.Id}/projects", new CreateFromTemplateRequest(new ProjectRequest("Z", ProjectType.Web, "1", ProjectStatus.Planned, Guid.NewGuid())), J)).StatusCode);
    }
}
