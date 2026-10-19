using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using Kronyx.Application.Calendars;
using Kronyx.Application.Projects;
using Kronyx.Application.Resources;
using Kronyx.Application.Schedules;
using Kronyx.Domain.Calendars;
using Kronyx.Domain.Projects;

namespace Kronyx.Tests.Api;

public class CalendarsApiTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private static readonly JsonSerializerOptions J = new(JsonSerializerDefaults.Web) { Converters = { new JsonStringEnumConverter() } };
    private readonly HttpClient _client = factory.CreateAuthenticatedClient();
    private static string Unique(string p) => $"{p}-{Guid.NewGuid():N}"[..20];
    private static readonly int[] Weekdays = [1, 2, 3, 4, 5];

    private async Task<Guid> NewProjectAsync()
        => (await (await _client.PostAsJsonAsync("/api/projects", new ProjectRequest(Unique("Proj"), ProjectType.Web, "1.0", ProjectStatus.Planned, null), J)).Content.ReadFromJsonAsync<ProjectResponse>(J))!.Id;

    private async Task<ResourceResponse> NewResourceAsync(Guid project, string name = "Ana")
        => (await (await _client.PostAsJsonAsync($"/api/projects/{project}/resources", new ResourceRequest(name, null, 10), J)).Content.ReadFromJsonAsync<ResourceResponse>(J))!;

    private async Task<List<CalendarResponse>> ListAsync(Guid project)
        => (await _client.GetFromJsonAsync<List<CalendarResponse>>($"/api/projects/{project}/calendars", J))!;

    [Fact]
    public async Task WithoutToken_ReturnsUnauthorized()
        => Assert.Equal(HttpStatusCode.Unauthorized, (await factory.CreateClient().GetAsync($"/api/projects/{Guid.NewGuid()}/calendars")).StatusCode);

    [Fact]
    public async Task UnknownProject_ReturnsNotFound()
        => Assert.Equal(HttpStatusCode.NotFound, (await _client.GetAsync($"/api/projects/{Guid.NewGuid()}/calendars")).StatusCode);

    [Fact]
    public async Task List_CreatesDefaultBaseCalendar()
    {
        var project = await NewProjectAsync();
        var list = await ListAsync(project);
        var only = Assert.Single(list);
        Assert.Equal(CalendarKind.Base, only.Kind);
        Assert.True(only.IsDefault);
        Assert.Equal(Weekdays, only.WorkDays);
        Assert.Single(await ListAsync(project)); // idempotente
    }

    [Fact]
    public async Task BaseCalendar_CrudAndDefaultSwitch()
    {
        var project = await NewProjectAsync();
        var def = (await ListAsync(project)).Single();

        var create = await _client.PostAsJsonAsync($"/api/projects/{project}/calendars", new CalendarRequest("Turno sábado", [1, 2, 3, 4, 5, 6], true), J);
        Assert.Equal(HttpStatusCode.Created, create.StatusCode);
        var created = (await create.Content.ReadFromJsonAsync<CalendarResponse>(J))!;
        Assert.True(created.IsDefault);
        Assert.Equal(6, created.WorkDays.Count);
        Assert.False((await ListAsync(project)).Single(c => c.Id == def.Id).IsDefault);

        var dup = await _client.PostAsJsonAsync($"/api/projects/{project}/calendars", new CalendarRequest("turno SÁBADO", Weekdays, false), J);
        Assert.Equal(HttpStatusCode.Conflict, dup.StatusCode);
        var none = await _client.PostAsJsonAsync($"/api/projects/{project}/calendars", new CalendarRequest("Vazio", [], false), J);
        Assert.Equal(HttpStatusCode.BadRequest, none.StatusCode);

        var put = await _client.PutAsJsonAsync($"/api/projects/{project}/calendars/{def.Id}", new CalendarRequest("Comercial", Weekdays, false), J);
        Assert.Equal("Comercial", (await put.Content.ReadFromJsonAsync<CalendarResponse>(J))!.Name);

        // o padrão atual não pode ser excluído; o outro pode
        Assert.Equal(HttpStatusCode.Conflict, (await _client.DeleteAsync($"/api/projects/{project}/calendars/{created.Id}")).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await _client.DeleteAsync($"/api/projects/{project}/calendars/{def.Id}")).StatusCode);
    }

    [Fact]
    public async Task BaseCalendar_AcceptsOnlyHolidays()
    {
        var project = await NewProjectAsync();
        var baseCal = (await ListAsync(project)).Single();
        var url = $"/api/projects/{project}/calendars/{baseCal.Id}/events";
        var ok = await _client.PostAsJsonAsync(url, new CalendarEventRequest(CalendarEventType.Holiday, "Natal", new(2026, 12, 25), new(2026, 12, 25)), J);
        Assert.Equal(HttpStatusCode.Created, ok.StatusCode);
        Assert.Single((await ok.Content.ReadFromJsonAsync<CalendarResponse>(J))!.Events);
        var bad = await _client.PostAsJsonAsync(url, new CalendarEventRequest(CalendarEventType.Vacation, "Férias", new(2026, 12, 1), new(2026, 12, 5)), J);
        Assert.Equal(HttpStatusCode.BadRequest, bad.StatusCode);
    }

    [Fact]
    public async Task ResourceCalendar_FollowsBase_AndKeepsOwnEvents()
    {
        var project = await NewProjectAsync();
        var def = (await ListAsync(project)).Single();
        var other = (await (await _client.PostAsJsonAsync($"/api/projects/{project}/calendars", new CalendarRequest("Plantão", [0, 1, 2, 3, 4, 5, 6], false), J)).Content.ReadFromJsonAsync<CalendarResponse>(J))!;
        var ana = await NewResourceAsync(project);

        var set = await _client.PutAsJsonAsync($"/api/projects/{project}/resources/{ana.Id}/calendar", new ResourceCalendarRequest(null), J);
        var mine = (await set.Content.ReadFromJsonAsync<CalendarResponse>(J))!;
        Assert.Equal(CalendarKind.Individual, mine.Kind);
        Assert.Equal("Ana", mine.Name);
        Assert.Equal(def.Id, mine.BaseCalendarId);   // sem informar, segue o padrão do projeto

        var add = await _client.PostAsJsonAsync($"/api/projects/{project}/calendars/{mine.Id}/events", new CalendarEventRequest(CalendarEventType.Vacation, "Férias", new(2026, 11, 2), new(2026, 11, 13)), J);
        Assert.Single((await add.Content.ReadFromJsonAsync<CalendarResponse>(J))!.Events);

        var moved = (await (await _client.PutAsJsonAsync($"/api/projects/{project}/resources/{ana.Id}/calendar", new ResourceCalendarRequest(other.Id), J)).Content.ReadFromJsonAsync<CalendarResponse>(J))!;
        Assert.Equal(mine.Id, moved.Id);              // atualiza o mesmo calendário
        Assert.Equal(other.Id, moved.BaseCalendarId);
        Assert.Equal(7, moved.WorkDays.Count);        // semana útil vem do base seguido
        Assert.Single(moved.Events);

        var list = await ListAsync(project);
        Assert.Equal(1, list.Single(c => c.Id == other.Id).Followers);
        Assert.Equal(HttpStatusCode.Conflict, (await _client.DeleteAsync($"/api/projects/{project}/calendars/{other.Id}")).StatusCode);
    }

    [Fact]
    public async Task ResourceCalendar_Validations()
    {
        var project = await NewProjectAsync();
        var ana = await NewResourceAsync(project);
        Assert.Equal(HttpStatusCode.NotFound, (await _client.PutAsJsonAsync($"/api/projects/{project}/resources/{Guid.NewGuid()}/calendar", new ResourceCalendarRequest(null), J)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await _client.PutAsJsonAsync($"/api/projects/{project}/resources/{ana.Id}/calendar", new ResourceCalendarRequest(Guid.NewGuid()), J)).StatusCode);
        var mine = (await (await _client.PutAsJsonAsync($"/api/projects/{project}/resources/{ana.Id}/calendar", new ResourceCalendarRequest(null), J)).Content.ReadFromJsonAsync<CalendarResponse>(J))!;
        // um individual não pode ser "base" de outro nem ser editado como base
        var bob = await NewResourceAsync(project, "Bob");
        Assert.Equal(HttpStatusCode.NotFound, (await _client.PutAsJsonAsync($"/api/projects/{project}/resources/{bob.Id}/calendar", new ResourceCalendarRequest(mine.Id), J)).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await _client.PutAsJsonAsync($"/api/projects/{project}/calendars/{mine.Id}", new CalendarRequest("X", Weekdays, false), J)).StatusCode);
    }

    [Fact]
    public async Task Events_UpdateDeleteAndValidate()
    {
        var project = await NewProjectAsync();
        var ana = await NewResourceAsync(project);
        var mine = (await (await _client.PutAsJsonAsync($"/api/projects/{project}/resources/{ana.Id}/calendar", new ResourceCalendarRequest(null), J)).Content.ReadFromJsonAsync<CalendarResponse>(J))!;
        var url = $"/api/projects/{project}/calendars/{mine.Id}/events";

        Assert.Equal(HttpStatusCode.BadRequest, (await _client.PostAsJsonAsync(url, new CalendarEventRequest(CalendarEventType.Leave, " ", new(2026, 11, 2), new(2026, 11, 3)), J)).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await _client.PostAsJsonAsync(url, new CalendarEventRequest(CalendarEventType.Leave, "Atestado", new(2026, 11, 5), new(2026, 11, 3)), J)).StatusCode);

        var added = (await (await _client.PostAsJsonAsync(url, new CalendarEventRequest(CalendarEventType.Leave, "Atestado", new(2026, 11, 2), new(2026, 11, 3)), J)).Content.ReadFromJsonAsync<CalendarResponse>(J))!;
        var ev = added.Events.Single();
        var upd = (await (await _client.PutAsJsonAsync($"{url}/{ev.Id}", new CalendarEventRequest(CalendarEventType.TimeOff, "Folga", new(2026, 11, 4), new(2026, 11, 4)), J)).Content.ReadFromJsonAsync<CalendarResponse>(J))!;
        Assert.Equal("Folga", upd.Events.Single().Title);
        Assert.Equal(HttpStatusCode.NotFound, (await _client.PutAsJsonAsync($"{url}/{Guid.NewGuid()}", new CalendarEventRequest(CalendarEventType.TimeOff, "X", new(2026, 11, 4), new(2026, 11, 4)), J)).StatusCode);

        var after = (await (await _client.DeleteAsync($"{url}/{ev.Id}")).Content.ReadFromJsonAsync<CalendarResponse>(J))!;
        Assert.Empty(after.Events);
    }

    [Fact]
    public async Task DeletingResource_RemovesItsCalendar()
    {
        var project = await NewProjectAsync();
        var ana = await NewResourceAsync(project);
        var mine = (await (await _client.PutAsJsonAsync($"/api/projects/{project}/resources/{ana.Id}/calendar", new ResourceCalendarRequest(null), J)).Content.ReadFromJsonAsync<CalendarResponse>(J))!;
        await _client.PostAsJsonAsync($"/api/projects/{project}/calendars/{mine.Id}/events", new CalendarEventRequest(CalendarEventType.Vacation, "Férias", new(2026, 11, 2), new(2026, 11, 6)), J);

        Assert.Equal(HttpStatusCode.NoContent, (await _client.DeleteAsync($"/api/projects/{project}/resources/{ana.Id}")).StatusCode);
        var list = await ListAsync(project);
        Assert.DoesNotContain(list, c => c.Kind == CalendarKind.Individual);
        Assert.Equal(0, list.Single().Followers);
    }

    private static readonly DateOnly Mon = new(2026, 10, 19); // segunda-feira

    private async Task<ScheduleResponse> TaskAsync(Guid project, int days, string resources)
    {
        var s = (await (await _client.PostAsJsonAsync($"/api/projects/{project}/schedule/tasks", new AddTaskRequest("T", null, days), J)).Content.ReadFromJsonAsync<ScheduleResponse>(J))!;
        var t = s.Tasks[^1];
        return (await (await _client.PutAsJsonAsync($"/api/projects/{project}/schedule/tasks/{t.Id}", new UpdateTaskRequest(t.Name, days, Mon, 0, resources, "", []), J)).Content.ReadFromJsonAsync<ScheduleResponse>(J))!;
    }

    private Task<ScheduleResponse> ScheduleAsync(Guid project)
        => _client.GetFromJsonAsync<ScheduleResponse>($"/api/projects/{project}/schedule", J)!;

    [Fact]
    public async Task BaseCalendar_HolidayAndWorkweek_RescheduleTheProject()
    {
        var project = await NewProjectAsync();
        var baseCal = (await ListAsync(project)).Single();
        var s = await TaskAsync(project, 5, "");
        Assert.Equal(new DateOnly(2026, 10, 23), s.Tasks[0].Finish);

        // feriado na quarta: a tarefa passa a terminar na segunda seguinte (e as datas são gravadas)
        await _client.PostAsJsonAsync($"/api/projects/{project}/calendars/{baseCal.Id}/events", new CalendarEventRequest(CalendarEventType.Holiday, "Feriado", new(2026, 10, 21), new(2026, 10, 21)), J);
        Assert.Equal(new DateOnly(2026, 10, 26), (await ScheduleAsync(project)).Tasks[0].Finish);

        // semana útil de segunda a sábado: o sábado passa a contar
        await _client.PutAsJsonAsync($"/api/projects/{project}/calendars/{baseCal.Id}", new CalendarRequest(baseCal.Name, [1, 2, 3, 4, 5, 6], true), J);
        Assert.Equal(new DateOnly(2026, 10, 24), (await ScheduleAsync(project)).Tasks[0].Finish);
    }

    [Fact]
    public async Task ResourceAbsence_ShiftsOnlyTasksOfThatResource()
    {
        var project = await NewProjectAsync();
        var ana = await NewResourceAsync(project, "Ana");
        var mine = (await (await _client.PutAsJsonAsync($"/api/projects/{project}/resources/{ana.Id}/calendar", new ResourceCalendarRequest(null), J)).Content.ReadFromJsonAsync<CalendarResponse>(J))!;
        await TaskAsync(project, 3, "Ana");
        var both = await TaskAsync(project, 3, "Bia");
        Assert.Equal(new DateOnly(2026, 10, 21), both.Tasks[0].Finish);

        await _client.PostAsJsonAsync($"/api/projects/{project}/calendars/{mine.Id}/events", new CalendarEventRequest(CalendarEventType.Vacation, "Férias", new(2026, 10, 20), new(2026, 10, 22)), J);
        var after = await ScheduleAsync(project);
        Assert.Equal(new DateOnly(2026, 10, 26), after.Tasks[0].Finish); // 19, 23, 26
        Assert.Equal(new DateOnly(2026, 10, 21), after.Tasks[1].Finish); // Bia segue o padrão

        // remover a ausência devolve as datas originais
        var ev = (await ListAsync(project)).Single(c => c.Id == mine.Id).Events.Single();
        await _client.DeleteAsync($"/api/projects/{project}/calendars/{mine.Id}/events/{ev.Id}");
        Assert.Equal(new DateOnly(2026, 10, 21), (await ScheduleAsync(project)).Tasks[0].Finish);
    }
}
