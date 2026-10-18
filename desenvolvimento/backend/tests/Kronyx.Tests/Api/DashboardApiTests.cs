using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using Kronyx.Application.Projects;
using Kronyx.Application.Schedules;
using Kronyx.Domain.Projects;

namespace Kronyx.Tests.Api;

public class DashboardApiTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private static readonly JsonSerializerOptions J = new(JsonSerializerDefaults.Web) { Converters = { new JsonStringEnumConverter() } };
    private readonly HttpClient _client = factory.CreateAuthenticatedClient();

    private async Task<Guid> NewProjectAsync(string name)
    {
        var r = await _client.PostAsJsonAsync("/api/projects", new ProjectRequest(name, ProjectType.Web, "1.0", ProjectStatus.Planned, null), J);
        return (await r.Content.ReadFromJsonAsync<ProjectResponse>(J))!.Id;
    }

    private Task<List<ProgressPointResponse>?> HistoryAsync(Guid p)
        => _client.GetFromJsonAsync<List<ProgressPointResponse>>($"/api/projects/{p}/dashboard/history", J);

    [Fact]
    public async Task History_RequiresTokenAndExistingProject()
    {
        Assert.Equal(HttpStatusCode.Unauthorized, (await factory.CreateClient().GetAsync($"/api/projects/{Guid.NewGuid()}/dashboard/history")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await _client.GetAsync($"/api/projects/{Guid.NewGuid()}/dashboard/history")).StatusCode);
    }

    [Fact]
    public async Task History_IsEmptyForProjectWithoutTasks()
    {
        var p = await NewProjectAsync("Sem tarefas");
        await _client.GetAsync($"/api/projects/{p}/schedule");

        Assert.Empty((await HistoryAsync(p))!);
    }

    [Fact]
    public async Task History_RecordsOneSnapshotPerDay_AndUpdatesIt()
    {
        var p = await NewProjectAsync("Histórico");
        var add = await _client.PostAsJsonAsync($"/api/projects/{p}/schedule/tasks", new AddTaskRequest("A", null, 4), J);
        var s = (await add.Content.ReadFromJsonAsync<ScheduleResponse>(J))!;
        await _client.PostAsJsonAsync($"/api/projects/{p}/schedule/tasks", new AddTaskRequest("B", s.Tasks[0].Id, 4), J);

        var first = (await HistoryAsync(p))!;
        Assert.Single(first);
        Assert.Equal((0, 2, 0), (first[0].PercentComplete, first[0].TotalTasks, first[0].DoneTasks));

        var close = await _client.PutAsJsonAsync($"/api/projects/{p}/schedule/tasks/{s.Tasks[0].Id}/status",
            new SetStatusRequest(s.Columns[^1].Id), J);
        Assert.True(close.IsSuccessStatusCode);

        var after = (await HistoryAsync(p))!;
        Assert.Single(after);                                             // mesmo dia: atualiza, não duplica
        Assert.Equal((50, 2, 1), (after[0].PercentComplete, after[0].TotalTasks, after[0].DoneTasks));

        await _client.GetAsync($"/api/projects/{p}/schedule");            // leitura sem mudança não cria outro ponto
        Assert.Single((await HistoryAsync(p))!);
    }
}
