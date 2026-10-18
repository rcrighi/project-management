using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using Kronyx.Application.Comments;
using Kronyx.Application.Projects;
using Kronyx.Application.Schedules;
using Kronyx.Domain.Comments;
using Kronyx.Domain.Projects;

namespace Kronyx.Tests.Api;

public class CommentsApiTests(ApiFactory factory) : IClassFixture<ApiFactory>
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

    private static async Task<List<CommentResponse>> ReadAsync(HttpResponseMessage r)
    {
        Assert.True(r.IsSuccessStatusCode, await r.Content.ReadAsStringAsync());
        return (await r.Content.ReadFromJsonAsync<List<CommentResponse>>(J))!;
    }

    [Fact]
    public async Task Endpoints_RequireToken()
    {
        var id = Guid.NewGuid();
        Assert.Equal(HttpStatusCode.Unauthorized, (await factory.CreateClient().GetAsync($"/api/projects/{id}/schedule/tasks/{id}/comments")).StatusCode);
    }

    [Fact]
    public async Task Add_Update_Delete_Roundtrip_NewestDayFirst()
    {
        var (p, t) = await NewTaskAsync("Diário");
        var url = $"/api/projects/{p}/schedule/tasks/{t}/comments";

        await ReadAsync(await _client.PostAsJsonAsync(url, new CommentRequest(CommentKind.Daily, "Daily de ontem", new DateOnly(2026, 10, 1)), J));
        var list = await ReadAsync(await _client.PostAsJsonAsync(url, new CommentRequest(CommentKind.Decision, "  Usar fila  ", new DateOnly(2026, 10, 5)), J));

        Assert.Equal(2, list.Count);
        Assert.Equal("Usar fila", list[0].Content);
        Assert.Equal(CommentKind.Decision, list[0].Kind);
        Assert.False(string.IsNullOrWhiteSpace(list[0].CreatedBy));

        var edited = await ReadAsync(await _client.PutAsJsonAsync($"/api/projects/{p}/comments/{list[0].Id}", new CommentRequest(CommentKind.Risk, "Fila adiada", null), J));
        Assert.Equal(CommentKind.Risk, edited[0].Kind);
        Assert.NotNull(edited[0].EditedAt);
        Assert.Equal(new DateOnly(2026, 10, 5), edited[0].OccurredOn);

        var after = await ReadAsync(await _client.DeleteAsync($"/api/projects/{p}/comments/{list[0].Id}"));
        Assert.Single(after);
    }

    [Fact]
    public async Task Add_RejectsEmptyContent_AndUnknownTask()
    {
        var (p, t) = await NewTaskAsync("Validações");
        Assert.Equal(HttpStatusCode.BadRequest, (await _client.PostAsJsonAsync($"/api/projects/{p}/schedule/tasks/{t}/comments", new CommentRequest(CommentKind.Note, "   ", null), J)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await _client.PostAsJsonAsync($"/api/projects/{p}/schedule/tasks/{Guid.NewGuid()}/comments", new CommentRequest(CommentKind.Note, "x", null), J)).StatusCode);
    }
}
