using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using Kronyx.Application.Alerts;
using Kronyx.Application.Projects;
using Kronyx.Application.Schedules;
using Kronyx.Domain.Alerts;
using Kronyx.Domain.Projects;

namespace Kronyx.Tests.Api;

public class AlertsApiTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private static readonly JsonSerializerOptions J = new(JsonSerializerDefaults.Web) { Converters = { new JsonStringEnumConverter() } };
    private readonly HttpClient _client = factory.CreateAuthenticatedClient();

    private async Task<Guid> NewProjectAsync(string name, ProjectStatus status = ProjectStatus.InProgress)
    {
        var r = await _client.PostAsJsonAsync("/api/projects", new ProjectRequest(name, ProjectType.Web, "1.0", status, null), J);
        return (await r.Content.ReadFromJsonAsync<ProjectResponse>(J))!.Id;
    }

    /// <summary>Tarefa de 2 dias úteis começando numa segunda-feira de 2020: já vencida há muito tempo.</summary>
    private async Task<Guid> AddOverdueTaskAsync(Guid project, string name, int percent = 0)
    {
        var add = await _client.PostAsJsonAsync($"/api/projects/{project}/schedule/tasks", new AddTaskRequest(name, null, 2), J);
        var id = (await add.Content.ReadFromJsonAsync<ScheduleResponse>(J))!.Tasks[^1].Id;
        var update = await _client.PutAsJsonAsync($"/api/projects/{project}/schedule/tasks/{id}",
            new UpdateTaskRequest(name, 2, new DateOnly(2020, 1, 6), percent, null, null, null), J);
        update.EnsureSuccessStatusCode();
        return id;
    }

    private Task<AlertsResponse?> AlertsAsync(string query = "") => _client.GetFromJsonAsync<AlertsResponse>($"/api/alerts{query}", J);

    [Fact]
    public async Task Alerts_RequireToken_AndExistingProject()
    {
        Assert.Equal(HttpStatusCode.Unauthorized, (await factory.CreateClient().GetAsync("/api/alerts")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await _client.GetAsync($"/api/alerts?projectId={Guid.NewGuid()}")).StatusCode);
    }

    [Fact]
    public async Task OverdueTask_AppearsWithDaysLate_AndDisappearsWhenCompleted()
    {
        var p = await NewProjectAsync("Atrasos");
        var taskId = await AddOverdueTaskAsync(p, "Entrega");

        var alerts = (await AlertsAsync($"?projectId={p}"))!;
        var a = Assert.Single(alerts.Items);
        Assert.Equal((AlertKind.TaskOverdue, taskId, "Entrega", new DateOnly(2020, 1, 7)), (a.Kind, a.TaskId, a.TaskName, a.Finish));
        Assert.True(a.Days > 365);
        Assert.Equal((1, 0, 0), (alerts.Overdue, alerts.DueSoon, alerts.Stale));

        await _client.PutAsJsonAsync($"/api/projects/{p}/schedule/tasks/{taskId}",
            new UpdateTaskRequest("Entrega", 2, new DateOnly(2020, 1, 6), 100, null, null, null), J);
        Assert.Empty((await AlertsAsync($"?projectId={p}"))!.Items);
    }

    [Fact]
    public async Task ProjectOnHold_DoesNotAlert_AndGlobalListCoversAllProjects()
    {
        var active = await NewProjectAsync("Ativo global");
        var held = await NewProjectAsync("Em espera", ProjectStatus.OnHold);
        await AddOverdueTaskAsync(active, "A");
        await AddOverdueTaskAsync(held, "B");

        var all = (await AlertsAsync())!;
        Assert.Contains(all.Items, a => a.ProjectId == active);
        Assert.DoesNotContain(all.Items, a => a.ProjectId == held);
    }

    [Fact]
    public async Task Thresholds_AreClamped_AndEchoedBack()
    {
        var a = (await AlertsAsync("?dueSoonDays=999&staleDays=0"))!;
        Assert.Equal((AlertRules.MaxDueSoonDays, 1), (a.DueSoonDays, a.StaleDays));
        var d = (await AlertsAsync())!;
        Assert.Equal((AlertRules.DefaultDueSoonDays, AlertRules.DefaultStaleDays), (d.DueSoonDays, d.StaleDays));
    }
}
