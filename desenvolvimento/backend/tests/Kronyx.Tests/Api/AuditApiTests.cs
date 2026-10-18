using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using Kronyx.Application.Audit;
using Kronyx.Application.Comments;
using Kronyx.Application.Impacts;
using Kronyx.Application.Projects;
using Kronyx.Application.Schedules;
using Kronyx.Domain.Audit;
using Kronyx.Domain.Comments;
using Kronyx.Domain.Impacts;
using Kronyx.Domain.Projects;

namespace Kronyx.Tests.Api;

public class AuditApiTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private static readonly JsonSerializerOptions J = new(JsonSerializerDefaults.Web) { Converters = { new JsonStringEnumConverter() } };
    private readonly HttpClient _client = factory.CreateAuthenticatedClient();

    private async Task<(Guid Project, ScheduleResponse Schedule)> NewProjectAsync(string name)
    {
        var p = await _client.PostAsJsonAsync("/api/projects", new ProjectRequest(name, ProjectType.Web, "1.0", ProjectStatus.Planned, null), J);
        var id = (await p.Content.ReadFromJsonAsync<ProjectResponse>(J))!.Id;
        var s = await _client.PostAsJsonAsync($"/api/projects/{id}/schedule/tasks", new AddTaskRequest("Tarefa A", null, 3), J);
        return (id, (await s.Content.ReadFromJsonAsync<ScheduleResponse>(J))!);
    }

    private async Task<List<AuditEntryResponse>> HistoryAsync(Guid p, Guid t)
        => (await _client.GetFromJsonAsync<List<AuditEntryResponse>>($"/api/projects/{p}/schedule/tasks/{t}/history", J))!;

    [Fact]
    public async Task Creation_And_Edits_AreAudited_WithFieldDiffs()
    {
        var (p, s) = await NewProjectAsync("Auditoria");
        var task = s.Tasks[0];

        var created = await HistoryAsync(p, task.Id);
        Assert.Equal(AuditAction.Created, Assert.Single(created).Action);

        var update = new UpdateTaskRequest("Tarefa A renomeada", 5, task.Start, 40, "Ana", "nota", []);
        var put = await _client.PutAsJsonAsync($"/api/projects/{p}/schedule/tasks/{task.Id}", update, J);
        Assert.True(put.IsSuccessStatusCode, await put.Content.ReadAsStringAsync());

        var history = await HistoryAsync(p, task.Id);
        Assert.Equal(2, history.Count);
        var entry = history[0];
        Assert.Equal(AuditAction.Updated, entry.Action);
        Assert.False(string.IsNullOrWhiteSpace(entry.ChangedBy));
        var name = Assert.Single(entry.Changes, c => c.Field == "name");
        Assert.Equal("Tarefa A", name.From);
        Assert.Equal("Tarefa A renomeada", name.To);
        Assert.Contains(entry.Changes, c => c.Field == "percentComplete" && c.From == "0" && c.To == "40");
        Assert.Contains(entry.Changes, c => c.Field == "resourceNames" && c.To == "Ana");
    }

    [Fact]
    public async Task NoOpUpdate_DoesNotCreateEntry()
    {
        var (p, s) = await NewProjectAsync("Sem mudança");
        var t = s.Tasks[0];
        await _client.PutAsJsonAsync($"/api/projects/{p}/schedule/tasks/{t.Id}", new UpdateTaskRequest(t.Name, t.DurationDays, t.Start, t.PercentComplete, t.ResourceNames, t.Notes, []), J);
        Assert.Single(await HistoryAsync(p, t.Id));
    }

    [Fact]
    public async Task Comments_AreAudited_OnAddEditRemove()
    {
        var (p, s) = await NewProjectAsync("Auditoria diário");
        var t = s.Tasks[0];
        var url = $"/api/projects/{p}/schedule/tasks/{t.Id}/comments";
        var list = await (await _client.PostAsJsonAsync(url, new CommentRequest(CommentKind.Daily, "Primeira", null), J)).Content.ReadFromJsonAsync<List<CommentResponse>>(J);
        var id = list![0].Id;
        await _client.PutAsJsonAsync($"/api/projects/{p}/comments/{id}", new CommentRequest(CommentKind.Decision, "Primeira", null), J);
        await _client.PutAsJsonAsync($"/api/projects/{p}/comments/{id}", new CommentRequest(CommentKind.Decision, "Primeira", null), J); // sem mudança
        await _client.DeleteAsync($"/api/projects/{p}/comments/{id}");

        var actions = (await HistoryAsync(p, t.Id)).Select(e => e.Action).Reverse().ToList();
        Assert.Equal([AuditAction.Created, AuditAction.CommentAdded, AuditAction.CommentEdited, AuditAction.CommentRemoved], actions);
        var edited = (await HistoryAsync(p, t.Id)).Single(e => e.Action == AuditAction.CommentEdited);
        Assert.Contains(edited.Changes, c => c.Field == "comment.kind" && c.From == "Daily" && c.To == "Decision");
    }

    [Fact]
    public async Task Impacts_AreAudited_IncludingResolveAndReopen()
    {
        var (p, s) = await NewProjectAsync("Auditoria impacto");
        var t = s.Tasks[0];
        var added = await (await _client.PostAsJsonAsync($"/api/projects/{p}/schedule/tasks/{t.Id}/impacts", new ImpactRequest(ImpactCategory.Technical, ImpactSeverity.High, "Servidor fora", 2), J)).Content.ReadFromJsonAsync<ScheduleResponse>(J);
        var id = added!.Tasks[0].Impacts[0].Id;
        var url = $"/api/projects/{p}/impacts/{id}";
        await _client.PutAsJsonAsync(url, new UpdateImpactRequest(ImpactCategory.Technical, ImpactSeverity.High, "Servidor fora", 2, true), J);
        await _client.PutAsJsonAsync(url, new UpdateImpactRequest(ImpactCategory.Technical, ImpactSeverity.Low, "Servidor fora", 2, false), J);
        await _client.DeleteAsync(url);

        var actions = (await HistoryAsync(p, t.Id)).Select(e => e.Action).Reverse().ToList();
        Assert.Equal([AuditAction.Created, AuditAction.ImpactAdded, AuditAction.ImpactResolved, AuditAction.ImpactReopened, AuditAction.ImpactRemoved], actions);
    }

    [Fact]
    public async Task ProjectHistory_ListsEntriesOfAllTasks_NewestFirst()
    {
        var (p, s) = await NewProjectAsync("Histórico do projeto");
        var a = s.Tasks[0];
        var second = await (await _client.PostAsJsonAsync($"/api/projects/{p}/schedule/tasks", new AddTaskRequest("Tarefa B", null, 2), J)).Content.ReadFromJsonAsync<ScheduleResponse>(J);
        var b = second!.Tasks.Single(t => t.Name == "Tarefa B");

        var history = (await _client.GetFromJsonAsync<List<AuditEntryResponse>>($"/api/projects/{p}/history", J))!;

        Assert.Contains(history, e => e.TaskId == a.Id && e.Action == AuditAction.Created);
        Assert.Contains(history, e => e.TaskId == b.Id && e.Action == AuditAction.Created);
        Assert.Equal(history.OrderByDescending(e => e.At).Select(e => e.Id), history.Select(e => e.Id));
        Assert.Single(await _client.GetFromJsonAsync<List<AuditEntryResponse>>($"/api/projects/{p}/history?take=1", J) ?? []);
    }
}
