using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using Kronyx.Application.Projects;
using Kronyx.Application.Schedules;
using Kronyx.Domain.Projects;
using Kronyx.Domain.Schedules;

namespace Kronyx.Tests.Api;

public class ScheduleApiTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private static readonly JsonSerializerOptions J = new(JsonSerializerDefaults.Web) { Converters = { new JsonStringEnumConverter() } };
    private static readonly DateOnly Mon = new(2026, 10, 19);
    private readonly HttpClient _client = factory.CreateAuthenticatedClient();

    private async Task<Guid> NewProjectAsync(string name = "Cronograma")
    {
        var r = await _client.PostAsJsonAsync("/api/projects", new ProjectRequest(name, ProjectType.Web, "1.0", ProjectStatus.Planned, null), J);
        return (await r.Content.ReadFromJsonAsync<ProjectResponse>(J))!.Id;
    }

    private static async Task<ScheduleResponse> ReadAsync(HttpResponseMessage r)
    {
        Assert.True(r.IsSuccessStatusCode, await r.Content.ReadAsStringAsync());
        return (await r.Content.ReadFromJsonAsync<ScheduleResponse>(J))!;
    }

    private async Task<ScheduleResponse> AddAsync(Guid project, string name, int dur, Guid? after = null)
        => await ReadAsync(await _client.PostAsJsonAsync($"/api/projects/{project}/schedule/tasks", new AddTaskRequest(name, after, dur), J));

    private async Task<ScheduleResponse> UpdateAsync(Guid project, ScheduleTaskResponse t, int? dur = null, DateOnly? start = null, params DependencyRequest[] preds)
        => await ReadAsync(await _client.PutAsJsonAsync($"/api/projects/{project}/schedule/tasks/{t.Id}",
            new UpdateTaskRequest(t.Name, dur ?? t.DurationDays, start ?? Mon, t.PercentComplete, t.ResourceNames, t.Notes, preds), J));

    [Fact]
    public async Task Endpoints_RequireToken_AndProjectMustExist()
    {
        Assert.Equal(HttpStatusCode.Unauthorized, (await factory.CreateClient().GetAsync($"/api/projects/{Guid.NewGuid()}/schedule")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await _client.GetAsync($"/api/projects/{Guid.NewGuid()}/schedule")).StatusCode);
    }

    [Fact]
    public async Task NewProject_HasEmptySchedule()
    {
        var schedule = await ReadAsync(await _client.GetAsync($"/api/projects/{await NewProjectAsync()}/schedule"));

        Assert.Empty(schedule.Tasks);
        Assert.Null(schedule.Start);
    }

    [Fact]
    public async Task FullFlow_AddLinkIndentMoveDelete()
    {
        var p = await NewProjectAsync("Fluxo completo");
        await AddAsync(p, "Planejamento", 1);
        var s = await AddAsync(p, "Levantamento", 3, null);
        s = await AddAsync(p, "Desenvolvimento", 5, s.Tasks[^1].Id);
        var (t1, t2, t3) = (s.Tasks[0], s.Tasks[1], s.Tasks[2]);
        Assert.Equal(["1", "2", "3"], s.Tasks.Select(t => t.Wbs));

        s = await UpdateAsync(p, t1, 3, Mon);
        s = await UpdateAsync(p, s.Tasks[1], 2, Mon);
        s = await UpdateAsync(p, s.Tasks[2], 4, Mon, new DependencyRequest(t2.Id, DependencyType.FS, 1));
        Assert.Equal(Mon, s.Tasks[1].Start);
        Assert.Equal(new DateOnly(2026, 10, 22), s.Tasks[2].Start);
        Assert.Equal(2, s.Tasks[2].Predecessors[0].RowNumber);

        // Vínculo com o próprio resumo é recusado.
        s = await UpdateAsync(p, s.Tasks[1], 2, Mon, new DependencyRequest(t1.Id, DependencyType.FS, 0));
        var circular = await _client.PostAsync($"/api/projects/{p}/schedule/tasks/{t2.Id}/indent", null);
        Assert.Equal(HttpStatusCode.BadRequest, circular.StatusCode);
        Assert.Contains("próprio resumo", await circular.Content.ReadAsStringAsync());
        s = await UpdateAsync(p, s.Tasks[1], 2, Mon);

        // Recuar: tarefa 1 vira resumo das seguintes.
        s = ReadAsyncSync(await _client.PostAsync($"/api/projects/{p}/schedule/tasks/{t2.Id}/indent", null));
        s = ReadAsyncSync(await _client.PostAsync($"/api/projects/{p}/schedule/tasks/{t3.Id}/indent", null));
        Assert.True(s.Tasks[0].IsSummary);
        Assert.Equal(["1", "1.1", "1.2"], s.Tasks.Select(t => t.Wbs));
        Assert.Equal(s.Tasks[2].Finish, s.Tasks[0].Finish);

        // Mover para baixo / para cima
        s = ReadAsyncSync(await _client.PostAsJsonAsync($"/api/projects/{p}/schedule/tasks/{t2.Id}/move", new MoveTaskRequest(MoveDirection.Down), J));
        Assert.Equal(["Planejamento", "Desenvolvimento", "Levantamento"], s.Tasks.Select(t => t.Name));

        // Excluir o resumo remove as subtarefas
        s = await ReadAsync(await _client.DeleteAsync($"/api/projects/{p}/schedule/tasks/{t1.Id}"));
        Assert.Empty(s.Tasks);
    }

    private static ScheduleResponse ReadAsyncSync(HttpResponseMessage r) => ReadAsync(r).GetAwaiter().GetResult();

    [Fact]
    public async Task Validation_Errors_ReturnBadRequest_AndDoNotPersist()
    {
        var p = await NewProjectAsync("Validação");
        var s = await AddAsync(p, "A", 2);
        s = await AddAsync(p, "B", 2, s.Tasks[0].Id);
        var (a, b) = (s.Tasks[0], s.Tasks[1]);

        var selfDep = await _client.PutAsJsonAsync($"/api/projects/{p}/schedule/tasks/{a.Id}",
            new UpdateTaskRequest("A", 2, Mon, 0, null, null, [new DependencyRequest(a.Id, DependencyType.FS, 0)]), J);
        Assert.Equal(HttpStatusCode.BadRequest, selfDep.StatusCode);

        await UpdateAsync(p, b, 2, Mon, new DependencyRequest(a.Id, DependencyType.FS, 0));
        var cycle = await _client.PutAsJsonAsync($"/api/projects/{p}/schedule/tasks/{a.Id}",
            new UpdateTaskRequest("A", 2, Mon, 0, null, null, [new DependencyRequest(b.Id, DependencyType.FS, 0)]), J);
        Assert.Equal(HttpStatusCode.BadRequest, cycle.StatusCode);
        Assert.Contains("circular", await cycle.Content.ReadAsStringAsync());

        var persisted = await ReadAsync(await _client.GetAsync($"/api/projects/{p}/schedule"));
        Assert.Empty(persisted.Tasks[0].Predecessors);

        Assert.Equal(HttpStatusCode.BadRequest, (await _client.PostAsync($"/api/projects/{p}/schedule/tasks/{a.Id}/outdent", null)).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await _client.PostAsync($"/api/projects/{p}/schedule/tasks/{a.Id}/indent", null)).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await _client.PostAsync($"/api/projects/{p}/schedule/tasks/{Guid.NewGuid()}/indent", null)).StatusCode);
    }

    [Fact]
    public async Task Schedule_IsPersistedBetweenRequests_AndProjectSummaryIsReturned()
    {
        var p = await NewProjectAsync("Persistência");
        var s = await AddAsync(p, "A", 5);
        await UpdateAsync(p, s.Tasks[0], 5, Mon);
        s = await AddAsync(p, "Marco", 0, s.Tasks[0].Id);

        var loaded = await ReadAsync(await _client.GetAsync($"/api/projects/{p}/schedule"));

        Assert.Equal(2, loaded.Tasks.Count);
        Assert.True(loaded.Tasks[1].IsMilestone);
        Assert.Equal(Mon, loaded.Start);
        Assert.Equal(new DateOnly(2026, 10, 23), loaded.Tasks[0].Finish);
    }
    [Fact]
    public async Task Baseline_IsSavedAndKeptWhileScheduleSlips_AndCanBeCleared()
    {
        var project = await NewProjectAsync();
        var s = await AddAsync(project, "A", 5);
        s = await AddAsync(project, "B", 2, s.Tasks[0].Id);
        s = await UpdateAsync(project, s.Tasks[1], preds: new DependencyRequest(s.Tasks[0].Id, DependencyType.FS, 0));
        Assert.False(s.HasBaseline);
        Assert.All(s.Tasks, t => Assert.Null(t.BaselineStart));

        s = await ReadAsync(await _client.PostAsync($"/api/projects/{project}/schedule/baseline", null));
        Assert.True(s.HasBaseline);
        var baselineFinish = s.Tasks[1].Finish;
        Assert.Equal(baselineFinish, s.Tasks[1].BaselineFinish);

        s = await UpdateAsync(project, s.Tasks[0], dur: 10);
        Assert.Equal(baselineFinish, s.Tasks[1].BaselineFinish);
        Assert.True(s.Tasks[1].Finish > baselineFinish);
        Assert.All(s.Tasks, t => Assert.True(t.IsCritical));

        s = await ReadAsync(await _client.DeleteAsync($"/api/projects/{project}/schedule/baseline"));
        Assert.False(s.HasBaseline);
        Assert.All(s.Tasks, t => Assert.Null(t.BaselineFinish));
    }

    [Fact]
    public async Task Baseline_WithoutTasks_IsRejected()
    {
        var r = await _client.PostAsync($"/api/projects/{await NewProjectAsync()}/schedule/baseline", null);
        Assert.Equal(HttpStatusCode.BadRequest, r.StatusCode);
    }

    [Fact]
    public async Task DuplicateTask_CopiesBlockWithShiftedDatesAndInternalLinks()
    {
        var p = await NewProjectAsync("Duplicar tarefa");
        var s = await AddAsync(p, "Fase", 1);
        s = await AddAsync(p, "Análise", 2, s.Tasks[0].Id);
        s = await AddAsync(p, "Construção", 3, s.Tasks[1].Id);
        s = await AddAsync(p, "Fora", 1, s.Tasks[2].Id);
        var (fase, analise, construcao, fora) = (s.Tasks[0], s.Tasks[1], s.Tasks[2], s.Tasks[3]);
        await _client.PostAsync($"/api/projects/{p}/schedule/tasks/{analise.Id}/indent", null);
        s = await ReadAsync(await _client.PostAsync($"/api/projects/{p}/schedule/tasks/{construcao.Id}/indent", null));
        s = await UpdateAsync(p, s.Tasks[1], 2, Mon);
        s = await UpdateAsync(p, s.Tasks[2], 3, Mon, new DependencyRequest(analise.Id, DependencyType.FS, 0));

        var r = await _client.PostAsJsonAsync($"/api/projects/{p}/schedule/tasks/{fase.Id}/duplicate", new DuplicateTaskRequest(7), J);
        s = await ReadAsync(r);

        Assert.Equal(["Fase", "Análise", "Construção", "Fase (cópia)", "Análise", "Construção", "Fora"], s.Tasks.Select(t => t.Name));
        Assert.Equal([0, 1, 1, 0, 1, 1, 0], s.Tasks.Select(t => t.Level));
        Assert.Equal(Mon.AddDays(7), s.Tasks[4].Start);
        // O vínculo entre Análise e Construção aponta para a cópia, não para o original.
        Assert.Equal(5, s.Tasks[5].Predecessors.Single().RowNumber);
        Assert.Equal(s.Tasks[4].Finish.AddDays(s.Tasks[4].Finish.DayOfWeek == DayOfWeek.Friday ? 3 : 1), s.Tasks[5].Start);
        Assert.All(s.Tasks.Skip(3).Take(3), t => Assert.Equal(0, t.PercentComplete));
    }

    [Fact]
    public async Task DuplicateTask_RejectsAbsurdShiftAndUnknownTask()
    {
        var p = await NewProjectAsync();
        var s = await AddAsync(p, "A", 1);
        Assert.Equal(HttpStatusCode.BadRequest, (await _client.PostAsJsonAsync($"/api/projects/{p}/schedule/tasks/{s.Tasks[0].Id}/duplicate", new DuplicateTaskRequest(99999), J)).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await _client.PostAsJsonAsync($"/api/projects/{p}/schedule/tasks/{Guid.NewGuid()}/duplicate", new DuplicateTaskRequest(), J)).StatusCode);
    }
}
