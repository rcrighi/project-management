using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using Kronyx.Application.Checklists;
using Kronyx.Application.Projects;
using Kronyx.Application.Schedules;
using Kronyx.Domain.Checklists;
using Kronyx.Domain.Common;
using Kronyx.Domain.Projects;

namespace Kronyx.Tests.Api;

public class ChecklistApiTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private static readonly JsonSerializerOptions J = new(JsonSerializerDefaults.Web) { Converters = { new JsonStringEnumConverter() } };
    private readonly HttpClient _client = factory.CreateAuthenticatedClient();

    private async Task<(Guid Project, Guid Task)> NewTaskAsync(string name)
    {
        var p = await _client.PostAsJsonAsync("/api/projects", new ProjectRequest(name, ProjectType.Web, "1.0", ProjectStatus.Planned, null), J);
        var project = (await p.Content.ReadFromJsonAsync<ProjectResponse>(J))!.Id;
        var s = await _client.PostAsJsonAsync($"/api/projects/{project}/schedule/tasks", new AddTaskRequest("Tarefa", null, 3), J);
        return (project, (await s.Content.ReadFromJsonAsync<ScheduleResponse>(J))!.Tasks[0].Id);
    }

    private static async Task<List<ChecklistItemResponse>> ReadAsync(HttpResponseMessage r)
    {
        Assert.True(r.IsSuccessStatusCode, await r.Content.ReadAsStringAsync());
        return (await r.Content.ReadFromJsonAsync<List<ChecklistItemResponse>>(J))!;
    }

    [Fact]
    public async Task Endpoints_RequireToken()
    {
        var id = Guid.NewGuid();
        Assert.Equal(HttpStatusCode.Unauthorized, (await factory.CreateClient().GetAsync($"/api/projects/{id}/schedule/tasks/{id}/checklist")).StatusCode);
    }

    [Fact]
    public async Task Add_Start_Complete_Reopen_Delete_Roundtrip()
    {
        var (p, t) = await NewTaskAsync("Checklist");
        var url = $"/api/projects/{p}/schedule/tasks/{t}/checklist";

        await ReadAsync(await _client.PostAsJsonAsync(url, new ChecklistItemRequest("  Levantar requisitos  ", ChecklistStatus.Todo), J));
        var list = await ReadAsync(await _client.PostAsJsonAsync(url, new ChecklistItemRequest("Validar com o cliente", ChecklistStatus.Todo), J));
        Assert.Equal(["Levantar requisitos", "Validar com o cliente"], list.Select(i => i.Title));
        Assert.All(list, i => { Assert.Equal(ChecklistStatus.Todo, i.Status); Assert.Null(i.StartedAt); Assert.Null(i.CompletedAt); Assert.False(string.IsNullOrWhiteSpace(i.CreatedBy)); });

        var id = list[0].Id;
        var started = await ReadAsync(await _client.PutAsJsonAsync($"/api/projects/{p}/checklist/{id}", new ChecklistItemRequest("Levantar requisitos", ChecklistStatus.Doing), J));
        Assert.Equal(ChecklistStatus.Doing, started[0].Status);
        Assert.NotNull(started[0].StartedAt);
        Assert.Null(started[0].CompletedAt);

        var done = await ReadAsync(await _client.PutAsJsonAsync($"/api/projects/{p}/checklist/{id}", new ChecklistItemRequest("Levantar requisitos (v2)", ChecklistStatus.Done), J));
        Assert.Equal("Levantar requisitos (v2)", done[0].Title);
        Assert.Equal(started[0].StartedAt, done[0].StartedAt); // o início original é preservado
        Assert.NotNull(done[0].CompletedAt);

        var reopened = await ReadAsync(await _client.PutAsJsonAsync($"/api/projects/{p}/checklist/{id}", new ChecklistItemRequest("Levantar requisitos (v2)", ChecklistStatus.Doing), J));
        Assert.Null(reopened[0].CompletedAt);
        Assert.Equal(started[0].StartedAt, reopened[0].StartedAt);

        var after = await ReadAsync(await _client.DeleteAsync($"/api/projects/{p}/checklist/{id}"));
        Assert.Single(after);
        Assert.Equal("Validar com o cliente", after[0].Title);
    }

    [Fact]
    public async Task Add_CanCreateAlreadyDone_WithStartAndCompletion()
    {
        var (p, t) = await NewTaskAsync("Checklist concluída");
        var list = await ReadAsync(await _client.PostAsJsonAsync($"/api/projects/{p}/schedule/tasks/{t}/checklist", new ChecklistItemRequest("Já feito", ChecklistStatus.Done), J));
        Assert.NotNull(list[0].StartedAt);
        Assert.NotNull(list[0].CompletedAt);
    }

    [Fact]
    public async Task Rejects_EmptyOrTooLongTitle_AndUnknownTargets()
    {
        var (p, t) = await NewTaskAsync("Checklist inválida");
        var url = $"/api/projects/{p}/schedule/tasks/{t}/checklist";
        Assert.Equal(HttpStatusCode.BadRequest, (await _client.PostAsJsonAsync(url, new ChecklistItemRequest("   ", ChecklistStatus.Todo), J)).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await _client.PostAsJsonAsync(url, new ChecklistItemRequest(new string('x', 201), ChecklistStatus.Todo), J)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await _client.GetAsync($"/api/projects/{p}/schedule/tasks/{Guid.NewGuid()}/checklist")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await _client.PutAsJsonAsync($"/api/projects/{p}/checklist/{Guid.NewGuid()}", new ChecklistItemRequest("x", ChecklistStatus.Done), J)).StatusCode);
        Assert.Empty(await ReadAsync(await _client.GetAsync(url)));
    }

    [Fact]
    public async Task DeletingTheTask_RemovesItsChecklist()
    {
        var (p, t) = await NewTaskAsync("Checklist some junto");
        await ReadAsync(await _client.PostAsJsonAsync($"/api/projects/{p}/schedule/tasks/{t}/checklist", new ChecklistItemRequest("Item", ChecklistStatus.Todo), J));
        Assert.True((await _client.DeleteAsync($"/api/projects/{p}/schedule/tasks/{t}")).IsSuccessStatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await _client.GetAsync($"/api/projects/{p}/schedule/tasks/{t}/checklist")).StatusCode);
    }

    [Fact]
    public void Transitions_SetAndClearTimestamps()
    {
        var t0 = new DateTime(2026, 10, 19, 9, 0, 0, DateTimeKind.Utc);
        var item = ChecklistItem.Create(Guid.NewGuid(), Guid.NewGuid(), "Item", 0, "u", t0);

        item.Update("Item", ChecklistStatus.Done, t0.AddHours(2)); // concluir direto grava início e conclusão
        Assert.Equal(t0.AddHours(2), item.StartedAt);
        Assert.Equal(t0.AddHours(2), item.CompletedAt);

        item.Update("Item", ChecklistStatus.Doing, t0.AddHours(3)); // reabrir: mantém o início, apaga a conclusão
        Assert.Equal(t0.AddHours(2), item.StartedAt);
        Assert.Null(item.CompletedAt);

        item.Update("Item", ChecklistStatus.Todo, t0.AddHours(4)); // voltar para "a fazer": apaga tudo
        Assert.Null(item.StartedAt);
        Assert.Null(item.CompletedAt);

        Assert.Throws<DomainException>(() => item.Update("Item", (ChecklistStatus)99, t0));
    }
}
