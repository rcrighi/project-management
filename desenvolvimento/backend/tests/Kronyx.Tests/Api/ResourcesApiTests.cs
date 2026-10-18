using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using Kronyx.Application.Projects;
using Kronyx.Application.Resources;
using Kronyx.Application.Schedules;
using Kronyx.Domain.Projects;

namespace Kronyx.Tests.Api;

public class ResourcesApiTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private static readonly JsonSerializerOptions J = new(JsonSerializerDefaults.Web) { Converters = { new JsonStringEnumConverter() } };
    private static readonly DateOnly Mon = new(2026, 10, 19);
    private readonly HttpClient _client = factory.CreateAuthenticatedClient();
    private static string Unique(string p) => $"{p}-{Guid.NewGuid():N}"[..20];

    private async Task<Guid> NewProjectAsync()
        => (await (await _client.PostAsJsonAsync("/api/projects", new ProjectRequest(Unique("Proj"), ProjectType.Web, "1.0", ProjectStatus.Planned, null), J)).Content.ReadFromJsonAsync<ProjectResponse>(J))!.Id;

    private Task<HttpResponseMessage> CreateAsync(Guid project, string name, decimal rate, string? role = null)
        => _client.PostAsJsonAsync($"/api/projects/{project}/resources", new ResourceRequest(name, role, rate), J);

    private async Task<ScheduleResponse> TaskWithResourcesAsync(Guid project, int days, string resources)
    {
        var s = (await (await _client.PostAsJsonAsync($"/api/projects/{project}/schedule/tasks", new AddTaskRequest("T", null, days), J)).Content.ReadFromJsonAsync<ScheduleResponse>(J))!;
        var t = s.Tasks[^1];
        return (await (await _client.PutAsJsonAsync($"/api/projects/{project}/schedule/tasks/{t.Id}", new UpdateTaskRequest(t.Name, days, Mon, 0, resources, "", []), J)).Content.ReadFromJsonAsync<ScheduleResponse>(J))!;
    }

    private async Task<string> TaskResourcesAsync(Guid project)
        => (await _client.GetFromJsonAsync<ScheduleResponse>($"/api/projects/{project}/schedule", J))!.Tasks[0].ResourceNames;

    [Fact]
    public async Task WithoutToken_ReturnsUnauthorized()
        => Assert.Equal(HttpStatusCode.Unauthorized, (await factory.CreateClient().GetAsync($"/api/projects/{Guid.NewGuid()}/resources")).StatusCode);

    [Fact]
    public async Task UnknownProject_ReturnsNotFound()
    {
        Assert.Equal(HttpStatusCode.NotFound, (await _client.GetAsync($"/api/projects/{Guid.NewGuid()}/resources")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await CreateAsync(Guid.NewGuid(), "X", 1)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await _client.GetAsync($"/api/projects/{Guid.NewGuid()}/cost")).StatusCode);
    }

    [Fact]
    public async Task Crud_FullFlow()
    {
        var project = await NewProjectAsync();
        var create = await CreateAsync(project, "Ana", 120.5m, "Dev");
        Assert.Equal(HttpStatusCode.Created, create.StatusCode);
        var created = (await create.Content.ReadFromJsonAsync<ResourceResponse>(J))!;
        Assert.Equal(120.5m, created.HourlyRate);

        var put = await _client.PutAsJsonAsync($"/api/projects/{project}/resources/{created.Id}", new ResourceRequest("Ana", "Tech Lead", 150m), J);
        Assert.Equal("Tech Lead", (await put.Content.ReadFromJsonAsync<ResourceResponse>(J))!.Role);

        Assert.Single((await _client.GetFromJsonAsync<List<ResourceResponse>>($"/api/projects/{project}/resources", J))!);
        Assert.Equal(HttpStatusCode.NoContent, (await _client.DeleteAsync($"/api/projects/{project}/resources/{created.Id}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await _client.GetAsync($"/api/projects/{project}/resources/{created.Id}")).StatusCode);
    }

    [Fact]
    public async Task EachProject_HasItsOwnResources()
    {
        var a = await NewProjectAsync();
        var b = await NewProjectAsync();
        var inA = (await (await CreateAsync(a, "Ana", 100)).Content.ReadFromJsonAsync<ResourceResponse>(J))!;

        Assert.Empty((await _client.GetFromJsonAsync<List<ResourceResponse>>($"/api/projects/{b}/resources", J))!);
        Assert.Equal(HttpStatusCode.NotFound, (await _client.GetAsync($"/api/projects/{b}/resources/{inA.Id}")).StatusCode);
        Assert.Equal(HttpStatusCode.Created, (await CreateAsync(b, "Ana", 80)).StatusCode); // mesmo nome em outro projeto é permitido
    }

    [Fact]
    public async Task Create_InvalidData_ReturnsBadRequest()
    {
        var project = await NewProjectAsync();
        Assert.Equal(HttpStatusCode.BadRequest, (await CreateAsync(project, "", 10)).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await CreateAsync(project, "Neg", -1)).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await CreateAsync(project, "A, B", 1)).StatusCode);
    }

    [Fact]
    public async Task Create_DuplicateNameInProjectIgnoringCase_ReturnsConflict()
    {
        var project = await NewProjectAsync();
        await CreateAsync(project, "Dup", 10);

        Assert.Equal(HttpStatusCode.Conflict, (await CreateAsync(project, "DUP", 20)).StatusCode);
    }

    [Fact]
    public async Task Rename_UpdatesTheNameInTasks_AndDelete_RemovesIt()
    {
        var project = await NewProjectAsync();
        var ana = (await (await CreateAsync(project, "Ana", 100)).Content.ReadFromJsonAsync<ResourceResponse>(J))!;
        await CreateAsync(project, "Bia", 50);
        await TaskWithResourcesAsync(project, 1, "Ana, Bia");

        await _client.PutAsJsonAsync($"/api/projects/{project}/resources/{ana.Id}", new ResourceRequest("Ana Souza", null, 100), J);
        Assert.Equal("Ana Souza, Bia", await TaskResourcesAsync(project));

        await _client.DeleteAsync($"/api/projects/{project}/resources/{ana.Id}");
        Assert.Equal("Bia", await TaskResourcesAsync(project));
    }

    [Fact]
    public async Task ProjectCost_SumsHoursTimesRate_ForRegisteredResources()
    {
        var project = await NewProjectAsync();
        await CreateAsync(project, "Ana", 100m);
        await CreateAsync(project, "Bia", 50m);
        await TaskWithResourcesAsync(project, 2, "Ana; Bia");   // 16 h cada
        await TaskWithResourcesAsync(project, 1, "Ana, Ghost"); // 8 h de Ana; Ghost não cadastrado

        var cost = (await _client.GetFromJsonAsync<ProjectCostResponse>($"/api/projects/{project}/cost", J))!;

        Assert.Equal(16 * 100m + 16 * 50m + 8 * 100m, cost.TotalCost);
        Assert.Equal(48m, cost.TotalHours); // Ghost foi cadastrado automaticamente com valor/hora 0
        Assert.Empty(cost.UnregisteredNames);
        Assert.Equal(0m, cost.Resources.Single(r => r.Name == "Ghost").Cost);
        Assert.Equal(2, cost.Tasks.Count);
        Assert.Equal(2400m, cost.Resources.Single(r => r.Name == "Ana").Cost);
    }

    [Fact]
    public async Task ProjectCost_IgnoresResourcesOfOtherProjects()
    {
        var a = await NewProjectAsync();
        var b = await NewProjectAsync();
        await CreateAsync(b, "Ana", 100m);
        await TaskWithResourcesAsync(a, 1, "Ana");

        var cost = (await _client.GetFromJsonAsync<ProjectCostResponse>($"/api/projects/{a}/cost", J))!;

        Assert.Equal(0m, cost.TotalCost); // o "Ana" do projeto a é outro recurso (valor/hora 0), não o do projeto b
        Assert.Equal(100m, (await _client.GetFromJsonAsync<List<ResourceResponse>>($"/api/projects/{b}/resources", J))!.Single().HourlyRate);
    }

    [Fact]
    public async Task TypingNewNamesInATask_RegistersThemAutomatically()
    {
        var project = await NewProjectAsync();
        await CreateAsync(project, "Ana", 100);
        await TaskWithResourcesAsync(project, 1, "ana; Caio, Duda");

        var list = (await _client.GetFromJsonAsync<List<ResourceResponse>>($"/api/projects/{project}/resources", J))!;

        Assert.Equal(["Ana", "Caio", "Duda"], list.Select(r => r.Name).ToArray());
        Assert.Equal(100m, list.Single(r => r.Name == "Ana").HourlyRate); // existente preservado
        Assert.Equal(0m, list.Single(r => r.Name == "Caio").HourlyRate);
        var cost = (await _client.GetFromJsonAsync<ProjectCostResponse>($"/api/projects/{project}/cost", J))!;
        Assert.Empty(cost.UnregisteredNames);
        Assert.Equal(800m, cost.TotalCost);
    }

    [Fact]
    public async Task ListingResources_BackfillsNamesAlreadyInTheSchedule()
    {
        var project = await NewProjectAsync();
        // tarefa criada sem passar pelo cadastro automático: grava o nome direto via cronograma sem recursos cadastrados
        var s = (await (await _client.PostAsJsonAsync($"/api/projects/{project}/schedule/tasks", new AddTaskRequest("T", null, 1), J)).Content.ReadFromJsonAsync<ScheduleResponse>(J))!;
        Assert.Empty((await _client.GetFromJsonAsync<List<ResourceResponse>>($"/api/projects/{project}/resources", J))!);
        await _client.PutAsJsonAsync($"/api/projects/{project}/schedule/tasks/{s.Tasks[0].Id}", new UpdateTaskRequest("T", 1, Mon, 0, "Fulano", "", []), J);

        var created = (await _client.GetFromJsonAsync<List<ResourceResponse>>($"/api/projects/{project}/resources", J))!;
        Assert.Equal("Fulano", Assert.Single(created).Name);
    }

    [Fact]
    public async Task ProjectCost_CarriesPlannedAndReturnValues_AndExecutedFollowsProgress()
    {
        var project = await NewProjectAsync();
        var put = await _client.PutAsJsonAsync($"/api/projects/{project}", new ProjectRequest("Com valores", ProjectType.Web, "1.0", ProjectStatus.Planned, null, 5000.456m, 20000m), J);
        Assert.Equal(HttpStatusCode.OK, put.StatusCode);
        var saved = (await put.Content.ReadFromJsonAsync<ProjectResponse>(J))!;
        Assert.Equal(5000.46m, saved.PlannedValue);
        Assert.Equal(20000m, saved.ReturnValue);

        await CreateAsync(project, "Ana", 100m);
        var s = await TaskWithResourcesAsync(project, 2, "Ana"); // 16 h × 100 = 1600
        var t = s.Tasks[0];
        await _client.PutAsJsonAsync($"/api/projects/{project}/schedule/tasks/{t.Id}", new UpdateTaskRequest(t.Name, 2, Mon, 25, "Ana", "", []), J);

        var cost = (await _client.GetFromJsonAsync<ProjectCostResponse>($"/api/projects/{project}/cost", J))!;

        Assert.Equal(1600m, cost.TotalCost);
        Assert.Equal(400m, cost.ExecutedCost); // 25%
        Assert.Equal(5000.46m, cost.PlannedValue);
        Assert.Equal(20000m, cost.ReturnValue);
    }

    [Fact]
    public async Task Project_RejectsNegativeValues()
    {
        var response = await _client.PostAsJsonAsync("/api/projects", new ProjectRequest("Neg", ProjectType.Web, "1", ProjectStatus.Planned, null, -1, 0), J);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }
}
