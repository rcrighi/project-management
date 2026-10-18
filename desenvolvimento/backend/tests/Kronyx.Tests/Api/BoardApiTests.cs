using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using Kronyx.Application.Boards;
using Kronyx.Application.Projects;
using Kronyx.Application.Schedules;
using Kronyx.Domain.Projects;
using Kronyx.Domain.Schedules;

namespace Kronyx.Tests.Api;

public class BoardApiTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private static readonly JsonSerializerOptions J = new(JsonSerializerDefaults.Web) { Converters = { new JsonStringEnumConverter() } };
    private readonly HttpClient _client = factory.CreateAuthenticatedClient();

    private async Task<Guid> NewProjectAsync(string name)
    {
        var r = await _client.PostAsJsonAsync("/api/projects", new ProjectRequest(name, ProjectType.Web, "1.0", ProjectStatus.Planned, null), J);
        return (await r.Content.ReadFromJsonAsync<ProjectResponse>(J))!.Id;
    }

    private static async Task<ScheduleResponse> ReadAsync(HttpResponseMessage r)
    {
        Assert.True(r.IsSuccessStatusCode, await r.Content.ReadAsStringAsync());
        return (await r.Content.ReadFromJsonAsync<ScheduleResponse>(J))!;
    }

    private async Task<ScheduleResponse> AddTaskAsync(Guid p, string name, int dur = 2)
        => await ReadAsync(await _client.PostAsJsonAsync($"/api/projects/{p}/schedule/tasks", new AddTaskRequest(name, null, dur), J));

    private Task<HttpResponseMessage> MoveAsync(Guid p, Guid task, Guid column)
        => _client.PutAsJsonAsync($"/api/projects/{p}/schedule/tasks/{task}/status", new SetStatusRequest(column), J);

    private Task<HttpResponseMessage> ConfigureAsync(Guid p, IReadOnlyList<ColumnRequest> columns, Dictionary<Guid, Guid>? reassign = null)
        => _client.PutAsJsonAsync($"/api/projects/{p}/board/columns", new ConfigureBoardRequest(columns, reassign), J);

    private static ColumnRequest Col(BoardColumnResponse c, string? name = null, int? wip = null)
        => new(c.Id, name ?? c.Name, c.Color, c.Category, wip ?? c.WipLimit);

    [Fact]
    public async Task NewProject_GetsAzureDefaultColumns_AndCardsStartInNew()
    {
        var p = await NewProjectAsync("Board padrão");
        var s = await AddTaskAsync(p, "Tarefa");

        Assert.Equal(["New", "Active", "Resolved", "Closed"], s.Columns.Select(c => c.Name));
        Assert.Equal([BoardStatus.New, BoardStatus.Active, BoardStatus.Resolved, BoardStatus.Closed], s.Columns.Select(c => c.Category));
        Assert.Equal(s.Columns[0].Id, s.Tasks[0].ColumnId);

        var again = await ReadAsync(await _client.GetAsync($"/api/projects/{p}/schedule"));
        Assert.Equal(s.Columns.Select(c => c.Id), again.Columns.Select(c => c.Id)); // não recria a cada leitura
    }

    [Fact]
    public async Task MoveCard_SetsStateFromColumn_AndSyncsPercent()
    {
        var p = await NewProjectAsync("Mover card");
        var s = await AddTaskAsync(p, "Tarefa", 4);
        var id = s.Tasks[0].Id;

        var closed = await ReadAsync(await MoveAsync(p, id, s.Columns[3].Id));
        Assert.Equal((BoardStatus.Closed, 100, s.Columns[3].Id), (closed.Tasks[0].Status, closed.Tasks[0].PercentComplete, closed.Tasks[0].ColumnId));

        var active = await ReadAsync(await MoveAsync(p, id, s.Columns[1].Id));
        Assert.Equal((BoardStatus.Active, 50), (active.Tasks[0].Status, active.Tasks[0].PercentComplete));

        Assert.Equal(HttpStatusCode.NotFound, (await MoveAsync(p, id, Guid.NewGuid())).StatusCode);
    }

    [Fact]
    public async Task MoveCard_RejectsSummaryTask()
    {
        var p = await NewProjectAsync("Resumo");
        var s = await AddTaskAsync(p, "Fase", 1);
        s = await ReadAsync(await _client.PostAsJsonAsync($"/api/projects/{p}/schedule/tasks", new AddTaskRequest("Filha", s.Tasks[0].Id, 2), J));
        await _client.PostAsync($"/api/projects/{p}/schedule/tasks/{s.Tasks[1].Id}/indent", null);

        Assert.Equal(HttpStatusCode.BadRequest, (await MoveAsync(p, s.Tasks[0].Id, s.Columns[1].Id)).StatusCode);
    }

    [Fact]
    public async Task Configure_RenamesAddsReordersAndSetsWip()
    {
        var p = await NewProjectAsync("Configurar");
        var s = await AddTaskAsync(p, "Tarefa");
        var c = s.Columns;

        var result = await ReadAsync(await ConfigureAsync(p,
        [
            Col(c[0], "Backlog"),
            new ColumnRequest(null, "Em revisão", "#8a2be2", BoardStatus.Active, 3),
            Col(c[1], "Fazendo", wip: 2),
            Col(c[2]),
            Col(c[3], "Feito"),
        ]));

        Assert.Equal(["Backlog", "Em revisão", "Fazendo", "Resolved", "Feito"], result.Columns.Select(x => x.Name));
        Assert.Equal([0, 1, 2, 3, 4], result.Columns.Select(x => x.Position));
        Assert.Equal(3, result.Columns[1].WipLimit);
        Assert.Equal("#8a2be2", result.Columns[1].Color);
        Assert.Equal(c[0].Id, result.Tasks[0].ColumnId);

        var persisted = await ReadAsync(await _client.GetAsync($"/api/projects/{p}/schedule"));
        Assert.Equal(["Backlog", "Em revisão", "Fazendo", "Resolved", "Feito"], persisted.Columns.Select(x => x.Name));
    }

    [Fact]
    public async Task Configure_CustomColumnInSameCategory_KeepsPercentAndHoldsTheCard()
    {
        var p = await NewProjectAsync("Coluna extra");
        var s = await AddTaskAsync(p, "Tarefa");
        var review = new ColumnRequest(null, "Em revisão", "#8a2be2", BoardStatus.Active, null);
        s = await ReadAsync(await ConfigureAsync(p, [Col(s.Columns[0]), Col(s.Columns[1]), review, Col(s.Columns[2]), Col(s.Columns[3])]));
        var reviewId = s.Columns[2].Id;

        var moved = await ReadAsync(await MoveAsync(p, s.Tasks[0].Id, s.Columns[1].Id));   // Active
        moved = await ReadAsync(await _client.PutAsJsonAsync($"/api/projects/{p}/schedule/tasks/{s.Tasks[0].Id}",
            new UpdateTaskRequest("Tarefa", 2, new DateOnly(2026, 10, 19), 30, null, null, []), J));
        moved = await ReadAsync(await MoveAsync(p, s.Tasks[0].Id, reviewId));              // Em revisão (mesmo estado)

        Assert.Equal(reviewId, moved.Tasks[0].ColumnId);
        Assert.Equal((BoardStatus.Active, 30), (moved.Tasks[0].Status, moved.Tasks[0].PercentComplete));
    }

    [Fact]
    public async Task Configure_DeletingColumn_ReassignsItsCards()
    {
        var p = await NewProjectAsync("Excluir coluna");
        var s = await AddTaskAsync(p, "Tarefa", 3);
        s = await ReadAsync(await MoveAsync(p, s.Tasks[0].Id, s.Columns[2].Id)); // Resolved
        Assert.Equal(90, s.Tasks[0].PercentComplete);
        var c = s.Columns;

        // Remove "Resolved" e manda o card para "Active".
        var result = await ReadAsync(await ConfigureAsync(p, [Col(c[0]), Col(c[1]), Col(c[3])], new() { [c[2].Id] = c[1].Id }));

        Assert.Equal(3, result.Columns.Count);
        Assert.Equal(c[1].Id, result.Tasks[0].ColumnId);
        Assert.Equal(BoardStatus.Active, result.Tasks[0].Status);
    }

    [Fact]
    public async Task Configure_DeletingColumnWithoutChoice_FallsBackToSameCategoryOrFirst()
    {
        var p = await NewProjectAsync("Sem escolha");
        var s = await AddTaskAsync(p, "Tarefa");
        s = await ReadAsync(await MoveAsync(p, s.Tasks[0].Id, s.Columns[2].Id)); // Resolved
        var c = s.Columns;

        var result = await ReadAsync(await ConfigureAsync(p, [Col(c[0]), Col(c[1]), Col(c[3])]));

        // Não há outra coluna "Resolved": o card vai para a primeira coluna do board.
        Assert.Equal(c[0].Id, result.Tasks[0].ColumnId);
        Assert.Equal(BoardStatus.New, result.Tasks[0].Status);
    }

    [Fact]
    public async Task Configure_ChangingCategory_UpdatesCardsInThatColumn()
    {
        var p = await NewProjectAsync("Mudar estado");
        var s = await AddTaskAsync(p, "Tarefa", 3);
        s = await ReadAsync(await MoveAsync(p, s.Tasks[0].Id, s.Columns[2].Id)); // Resolved (90%)
        var c = s.Columns;

        // "Resolved" passa a representar o estado Closed (concluído).
        var result = await ReadAsync(await ConfigureAsync(p, [Col(c[0]), Col(c[1]), new ColumnRequest(c[2].Id, "Resolved", c[2].Color, BoardStatus.Closed, null), Col(c[3])]));

        Assert.Equal((BoardStatus.Closed, 100, c[2].Id), (result.Tasks[0].Status, result.Tasks[0].PercentComplete, result.Tasks[0].ColumnId));
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public async Task Configure_RejectsBlankName(string name)
    {
        var s = await AddTaskAsync(await NewProjectAsync($"Nome {name.Length}"), "T");
        var r = await ConfigureAsync(s.ProjectId, [new ColumnRequest(s.Columns[0].Id, name, "#b2b2b2", BoardStatus.New, null), Col(s.Columns[1]), Col(s.Columns[3])]);
        Assert.Equal(HttpStatusCode.BadRequest, r.StatusCode);
    }

    [Fact]
    public async Task Configure_Validations()
    {
        var p = await NewProjectAsync("Validações");
        var c = (await AddTaskAsync(p, "T")).Columns;

        Assert.Equal(HttpStatusCode.BadRequest, (await ConfigureAsync(p, [Col(c[1]), Col(c[3])])).StatusCode);            // sem estado New
        Assert.Equal(HttpStatusCode.BadRequest, (await ConfigureAsync(p, [Col(c[0]), Col(c[1])])).StatusCode);            // sem estado Closed
        Assert.Equal(HttpStatusCode.BadRequest, (await ConfigureAsync(p, [Col(c[0]), Col(c[1], "new"), Col(c[3])])).StatusCode); // nome repetido
        Assert.Equal(HttpStatusCode.BadRequest, (await ConfigureAsync(p, [new ColumnRequest(c[0].Id, "A", "vermelho", BoardStatus.New, null), Col(c[1]), Col(c[3])])).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await ConfigureAsync(p, [Col(c[0], wip: 0), Col(c[1]), Col(c[3])])).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await ConfigureAsync(p, [Col(c[0], new string('x', 31)), Col(c[1]), Col(c[3])])).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await ConfigureAsync(p, [new ColumnRequest(Guid.NewGuid(), "Fantasma", "#000000", BoardStatus.New, null), Col(c[1]), Col(c[3])])).StatusCode);
        var tooMany = Enumerable.Range(0, 13).Select(i => new ColumnRequest(null, $"C{i}", "#112233", (BoardStatus)(i % 3 == 2 ? 3 : i % 3), null)).ToList();
        Assert.Equal(HttpStatusCode.BadRequest, (await ConfigureAsync(p, tooMany)).StatusCode);

        var unchanged = await ReadAsync(await _client.GetAsync($"/api/projects/{p}/schedule"));
        Assert.Equal(4, unchanged.Columns.Count);
    }

    [Fact]
    public async Task Configure_RequiresTokenAndExistingProject()
    {
        var columns = new[] { new ColumnRequest(null, "A", "#000000", BoardStatus.New, null) };
        var anon = await factory.CreateClient().PutAsJsonAsync($"/api/projects/{Guid.NewGuid()}/board/columns", new ConfigureBoardRequest(columns, null), J);
        Assert.Equal(HttpStatusCode.Unauthorized, anon.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await ConfigureAsync(Guid.NewGuid(), columns)).StatusCode);
    }
}
