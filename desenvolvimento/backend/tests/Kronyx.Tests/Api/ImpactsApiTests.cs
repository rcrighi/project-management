using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using Kronyx.Application.Impacts;
using Kronyx.Application.Projects;
using Kronyx.Application.Schedules;
using Kronyx.Domain.Impacts;
using Kronyx.Domain.Projects;

namespace Kronyx.Tests.Api;

public class ImpactsApiTests(ApiFactory factory) : IClassFixture<ApiFactory>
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

    private async Task<ScheduleResponse> AddTaskAsync(Guid p, string name, Guid? after = null)
        => await ReadAsync(await _client.PostAsJsonAsync($"/api/projects/{p}/schedule/tasks", new AddTaskRequest(name, after, 3), J));

    private Task<HttpResponseMessage> AddImpactAsync(Guid p, Guid task, string description = "Cliente não aprovou o protótipo", int delay = 3, ImpactCategory category = ImpactCategory.ClientApproval)
        => _client.PostAsJsonAsync($"/api/projects/{p}/schedule/tasks/{task}/impacts", new ImpactRequest(category, ImpactSeverity.High, description, delay), J);

    [Fact]
    public async Task Endpoints_RequireToken()
    {
        var anon = factory.CreateClient();
        var id = Guid.NewGuid();
        Assert.Equal(HttpStatusCode.Unauthorized, (await anon.PostAsJsonAsync($"/api/projects/{id}/schedule/tasks/{id}/impacts", new ImpactRequest(ImpactCategory.Other, ImpactSeverity.Low, "x", 0), J)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await anon.DeleteAsync($"/api/projects/{id}/impacts/{id}")).StatusCode);
    }

    [Fact]
    public async Task Reasons_CanBeAddedUsedAndRemoved_WithoutLosingTheImpactText()
    {
        var p = await NewProjectAsync("Motivos próprios");
        var s = await AddTaskAsync(p, "Tarefa");

        var created = await _client.PostAsJsonAsync($"/api/projects/{p}/impact-reasons", new ImpactReasonRequest("Greve de transportes"), J);
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        var list = (await created.Content.ReadFromJsonAsync<List<ImpactReasonResponse>>(J))!;
        Assert.Equal("Greve de transportes", Assert.Single(list).Name);
        Assert.Equal(HttpStatusCode.Conflict, (await _client.PostAsJsonAsync($"/api/projects/{p}/impact-reasons", new ImpactReasonRequest("greve de transportes"), J)).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await _client.PostAsJsonAsync($"/api/projects/{p}/impact-reasons", new ImpactReasonRequest("  "), J)).StatusCode);

        var result = await ReadAsync(await _client.PostAsJsonAsync($"/api/projects/{p}/schedule/tasks/{s.Tasks[0].Id}/impacts",
            new ImpactRequest(ImpactCategory.Other, ImpactSeverity.Low, "Equipe sem transporte", 1, "Greve de transportes"), J));
        Assert.Equal("Greve de transportes", Assert.Single(result.Tasks[0].Impacts).Reason);

        var renamed = await _client.PutAsJsonAsync($"/api/projects/{p}/impact-reasons/{list[0].Id}", new ImpactReasonRequest("Paralisação"), J);
        Assert.Equal("Paralisação", Assert.Single((await renamed.Content.ReadFromJsonAsync<List<ImpactReasonResponse>>(J))!).Name);
        var sched = await ReadAsync(await _client.GetAsync($"/api/projects/{p}/schedule"));
        Assert.Equal("Paralisação", Assert.Single(sched.Tasks[0].Impacts).Reason);

        var after = await _client.DeleteAsync($"/api/projects/{p}/impact-reasons/{list[0].Id}");
        Assert.Empty((await after.Content.ReadFromJsonAsync<List<ImpactReasonResponse>>(J))!);
        Assert.Equal(HttpStatusCode.NotFound, (await _client.DeleteAsync($"/api/projects/{p}/impact-reasons/{list[0].Id}")).StatusCode);
    }

    [Fact]
    public async Task Add_AttachesImpactToTask_WithAuthorFromToken()
    {
        var p = await NewProjectAsync("Impacto simples");
        var s = await AddTaskAsync(p, "Tarefa");

        var result = await ReadAsync(await AddImpactAsync(p, s.Tasks[0].Id));

        var impact = Assert.Single(result.Tasks[0].Impacts);
        Assert.Equal((ImpactCategory.ClientApproval, ImpactSeverity.High, 3, false), (impact.Category, impact.Severity, impact.DelayDays, impact.Resolved));
        Assert.Equal("admin", impact.CreatedBy);
        Assert.Equal(s.Tasks[0].Id, impact.TaskId);
    }

    [Fact]
    public async Task Impacts_ArePersistedAndReturnedWithTheSchedule()
    {
        var p = await NewProjectAsync("Persistência de impactos");
        var s = await AddTaskAsync(p, "A");
        s = await AddTaskAsync(p, "B", s.Tasks[0].Id);
        await AddImpactAsync(p, s.Tasks[1].Id, "Falta de ambiente de testes", 2, ImpactCategory.Resources);

        var loaded = await ReadAsync(await _client.GetAsync($"/api/projects/{p}/schedule"));

        Assert.Empty(loaded.Tasks[0].Impacts);
        Assert.Equal("Falta de ambiente de testes", Assert.Single(loaded.Tasks[1].Impacts).Description);
    }

    [Fact]
    public async Task Update_EditsFields_AndResolveStampsDate_ThenReopen()
    {
        var p = await NewProjectAsync("Resolver impacto");
        var s = await AddTaskAsync(p, "Tarefa");
        var created = (await ReadAsync(await AddImpactAsync(p, s.Tasks[0].Id))).Tasks[0].Impacts[0];

        var resolved = await ReadAsync(await _client.PutAsJsonAsync($"/api/projects/{p}/impacts/{created.Id}",
            new UpdateImpactRequest(ImpactCategory.Technical, ImpactSeverity.Low, "Corrigido o ambiente", 1, true), J));
        var r = resolved.Tasks[0].Impacts[0];
        Assert.Equal((ImpactCategory.Technical, ImpactSeverity.Low, "Corrigido o ambiente", 1, true), (r.Category, r.Severity, r.Description, r.DelayDays, r.Resolved));
        Assert.NotNull(r.ResolvedAt);

        var reopened = await ReadAsync(await _client.PutAsJsonAsync($"/api/projects/{p}/impacts/{created.Id}",
            new UpdateImpactRequest(ImpactCategory.Technical, ImpactSeverity.Low, "Corrigido o ambiente", 1, false), J));
        Assert.False(reopened.Tasks[0].Impacts[0].Resolved);
        Assert.Null(reopened.Tasks[0].Impacts[0].ResolvedAt);
    }

    [Fact]
    public async Task OpenImpactsComeBeforeResolvedOnes()
    {
        var p = await NewProjectAsync("Ordem dos impactos");
        var s = await AddTaskAsync(p, "Tarefa");
        var first = (await ReadAsync(await AddImpactAsync(p, s.Tasks[0].Id, "Primeiro"))).Tasks[0].Impacts[0];
        await ReadAsync(await AddImpactAsync(p, s.Tasks[0].Id, "Segundo"));
        await _client.PutAsJsonAsync($"/api/projects/{p}/impacts/{first.Id}", new UpdateImpactRequest(first.Category, first.Severity, first.Description, first.DelayDays, true), J);

        var impacts = (await ReadAsync(await _client.GetAsync($"/api/projects/{p}/schedule"))).Tasks[0].Impacts;

        Assert.Equal(["Segundo", "Primeiro"], impacts.Select(i => i.Description));
    }

    [Fact]
    public async Task Delete_RemovesImpact()
    {
        var p = await NewProjectAsync("Excluir impacto");
        var s = await AddTaskAsync(p, "Tarefa");
        var created = (await ReadAsync(await AddImpactAsync(p, s.Tasks[0].Id))).Tasks[0].Impacts[0];

        var after = await ReadAsync(await _client.DeleteAsync($"/api/projects/{p}/impacts/{created.Id}"));

        Assert.Empty(after.Tasks[0].Impacts);
        Assert.Equal(HttpStatusCode.NotFound, (await _client.DeleteAsync($"/api/projects/{p}/impacts/{created.Id}")).StatusCode);
    }

    [Fact]
    public async Task DeletingTheTask_RemovesItsImpacts()
    {
        var p = await NewProjectAsync("Tarefa excluída");
        var s = await AddTaskAsync(p, "A");
        s = await AddTaskAsync(p, "B", s.Tasks[0].Id);
        var impact = (await ReadAsync(await AddImpactAsync(p, s.Tasks[1].Id))).Tasks[1].Impacts[0];

        await _client.DeleteAsync($"/api/projects/{p}/schedule/tasks/{s.Tasks[1].Id}");

        Assert.Equal(HttpStatusCode.NotFound, (await _client.DeleteAsync($"/api/projects/{p}/impacts/{impact.Id}")).StatusCode);
    }

    [Fact]
    public async Task Validation_RejectsBlankDescription_UnknownTask_AndSummaryTask()
    {
        var p = await NewProjectAsync("Validação de impactos");
        var s = await AddTaskAsync(p, "Fase");
        s = await AddTaskAsync(p, "Filha", s.Tasks[0].Id);
        await _client.PostAsync($"/api/projects/{p}/schedule/tasks/{s.Tasks[1].Id}/indent", null);

        Assert.Equal(HttpStatusCode.BadRequest, (await AddImpactAsync(p, s.Tasks[1].Id, "   ")).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await AddImpactAsync(p, s.Tasks[1].Id, "ok", -1)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await AddImpactAsync(p, Guid.NewGuid())).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await AddImpactAsync(Guid.NewGuid(), s.Tasks[1].Id)).StatusCode);

        var summary = await AddImpactAsync(p, s.Tasks[0].Id);                  // a primeira tarefa virou resumo
        Assert.Equal(HttpStatusCode.BadRequest, summary.StatusCode);
        Assert.Contains("atividades", await summary.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task ImpactFromAnotherProject_CannotBeChanged()
    {
        var p1 = await NewProjectAsync("Projeto 1");
        var p2 = await NewProjectAsync("Projeto 2");
        var s = await AddTaskAsync(p1, "Tarefa");
        var impact = (await ReadAsync(await AddImpactAsync(p1, s.Tasks[0].Id))).Tasks[0].Impacts[0];

        Assert.Equal(HttpStatusCode.NotFound, (await _client.DeleteAsync($"/api/projects/{p2}/impacts/{impact.Id}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await _client.PutAsJsonAsync($"/api/projects/{p2}/impacts/{impact.Id}",
            new UpdateImpactRequest(impact.Category, impact.Severity, impact.Description, impact.DelayDays, true), J)).StatusCode);
    }
}
