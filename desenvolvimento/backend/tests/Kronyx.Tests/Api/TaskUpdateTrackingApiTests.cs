using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using Kronyx.Application.Alerts;
using Kronyx.Application.Comments;
using Kronyx.Application.Impacts;
using Kronyx.Application.Notifications;
using Kronyx.Application.Projects;
using Kronyx.Application.Schedules;
using Kronyx.Domain.Alerts;
using Kronyx.Domain.Comments;
using Kronyx.Domain.Impacts;
using Kronyx.Domain.Notifications;
using Kronyx.Domain.Projects;
using Kronyx.Domain.Settings;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Kronyx.Tests.Api;

/// <summary>Relógio que os testes avançam à vontade: "ontem", "hoje", "segunda-feira"…</summary>
public class SteppingClock(DateTime start) : TimeProvider
{
    public DateTime Now { get; set; } = start;
    public override DateTimeOffset GetUtcNow() => new(DateTime.SpecifyKind(Now, DateTimeKind.Utc));
}

public class TaskUpdateTrackingApiTests : IClassFixture<ApiFactory>
{
    private static readonly JsonSerializerOptions J = new(JsonSerializerDefaults.Web) { Converters = { new JsonStringEnumConverter() } };
    // 2026-10-19 é uma segunda-feira.
    private static DateTime At(int day, int hour = 9) => new(2026, 10, day, hour, 0, 0, DateTimeKind.Utc);
    private readonly SteppingClock _clock = new(At(19));
    private readonly RecordingEmailSender _email = new();
    private readonly Microsoft.AspNetCore.Mvc.Testing.WebApplicationFactory<Program> _factory;
    private readonly HttpClient _client;

    public TaskUpdateTrackingApiTests(ApiFactory factory)
    {
        _factory = factory.WithWebHostBuilder(b =>
        {
            b.UseSetting("TaskUpdates:Enabled", "false"); // os testes chamam o serviço diretamente
            b.ConfigureServices(s =>
            {
                s.RemoveAll<TimeProvider>();
                s.AddSingleton<TimeProvider>(_clock);
                s.RemoveAll<IEmailSender>();
                s.AddSingleton<IEmailSender>(_email);
            });
        });
        _client = _factory.CreateClient();
        var login = _client.PostAsJsonAsync("/api/auth/login", new Kronyx.Application.Auth.LoginRequest("admin", "admin123")).GetAwaiter().GetResult();
        _client.DefaultRequestHeaders.Authorization = new("Bearer", login.Content.ReadFromJsonAsync<Kronyx.Application.Auth.LoginResponse>().GetAwaiter().GetResult()!.Token);
        _client.PutAsJsonAsync("/api/settings/notifications", new NotificationSettingsRequest(true, "smtp.teste.com", 587, SmtpSecurity.StartTls, "u", "senha", false, "Kronyx", "robo@teste.com"), J).GetAwaiter().GetResult();
    }

    private async Task<Guid> NewProjectAsync(ProjectStatus status = ProjectStatus.InProgress)
        => (await (await _client.PostAsJsonAsync("/api/projects", new ProjectRequest("Acomp " + Guid.NewGuid().ToString("N")[..6], ProjectType.Web, "1.0", status, null), J)).Content.ReadFromJsonAsync<ProjectResponse>(J))!.Id;

    private string Settings(Guid p) => $"/api/projects/{p}/notification-settings";

    private Task<HttpResponseMessage> Save(Guid p, int? taskUpdateDays, bool email = true)
        => _client.PutAsJsonAsync(Settings(p), new ProjectNotificationSettingsRequest(email, Enum.GetValues<NotificationCategory>(), null, null, taskUpdateDays), J);

    /// <summary>Tarefa que, no relógio atual, está prevista para começar hoje.</summary>
    private async Task<ScheduleTaskResponse> AddTaskAsync(Guid project, string name = "Integrar gateway")
    {
        var add = (await (await _client.PostAsJsonAsync($"/api/projects/{project}/schedule/tasks", new AddTaskRequest(name, null, 4), J)).Content.ReadFromJsonAsync<ScheduleResponse>(J))!;
        return add.Tasks[^1];
    }

    private async Task<TaskUpdateReport> Preview(Guid p, int? days = null)
        => (await _client.GetFromJsonAsync<TaskUpdateReport>($"{Settings(p)}/task-updates{(days is null ? "" : $"?days={days}")}", J))!;

    private Task<HttpResponseMessage> EditTask(Guid p, ScheduleTaskResponse t, string? name = null, int? percent = null, string? notes = null, int? duration = null)
        => _client.PutAsJsonAsync($"/api/projects/{p}/schedule/tasks/{t.Id}", new UpdateTaskRequest(name ?? t.Name, duration ?? t.DurationDays, t.PlannedStart, percent ?? t.PercentComplete, t.ResourceNames, notes ?? t.Notes, []), J);

    // ---------- configuração ----------

    [Fact]
    public async Task Setting_IsOffByDefault_SavedAndValidated()
    {
        var p = await NewProjectAsync();
        var initial = (await _client.GetFromJsonAsync<ProjectNotificationSettingsResponse>(Settings(p), J))!;
        Assert.Null(initial.TaskUpdateDays);
        Assert.Equal(1, initial.DefaultTaskUpdateDays);

        var saved = (await (await Save(p, 2)).Content.ReadFromJsonAsync<ProjectNotificationSettingsResponse>(J))!;
        Assert.Equal(2, saved.TaskUpdateDays);
        Assert.Equal(2, (await _client.GetFromJsonAsync<ProjectNotificationSettingsResponse>(Settings(p), J))!.TaskUpdateDays);
        Assert.Null((await (await Save(p, null)).Content.ReadFromJsonAsync<ProjectNotificationSettingsResponse>(J))!.TaskUpdateDays);

        Assert.Equal(HttpStatusCode.BadRequest, (await Save(p, 0)).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await Save(p, 31)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await Save(p, 1)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await Save(p, 30)).StatusCode);
    }

    // ---------- o exemplo: previsto para ontem, hoje precisa de atualização ----------

    [Fact]
    public async Task TaskDueToStartYesterday_NeedsAnUpdateToday()
    {
        var p = await NewProjectAsync();
        await AddTaskAsync(p);                                 // segunda 19: prevista para começar hoje
        Assert.Empty((await Preview(p, 1)).Items);             // no próprio dia ainda não precisa

        _clock.Now = At(20);                                   // terça: o início foi ontem
        var report = await Preview(p, 1);
        var item = Assert.Single(report.Items);
        Assert.Equal(("Integrar gateway", 1, 1), (item.Name, item.IdleWorkdays, item.RowNumber));
        Assert.Equal(new DateOnly(2026, 10, 19), item.Start);
        Assert.Null(item.LastUpdate);
        Assert.Equal(1, report.InExecution);
        Assert.Equal(HttpStatusCode.OK, (await _client.GetAsync($"/api/projects/{p}/notification-settings/task-updates")).StatusCode);
    }

    [Fact]
    public async Task ProgressEvolution_CountsAsUpdate()
    {
        var p = await NewProjectAsync();
        var t = await AddTaskAsync(p);
        _clock.Now = At(20);
        Assert.Single((await Preview(p, 1)).Items);

        await EditTask(p, t, percent: 25);
        var after = await Preview(p, 1);
        Assert.Empty(after.Items);
        _clock.Now = At(21);                                   // no dia seguinte precisa de nova atualização
        Assert.Equal(new DateOnly(2026, 10, 20), Assert.Single((await Preview(p, 1)).Items).LastUpdate);
    }

    [Fact]
    public async Task WithoutEvolution_ADiaryNote_JustifiesIt()
    {
        var p = await NewProjectAsync();
        var t = await AddTaskAsync(p);
        _clock.Now = At(20);
        Assert.Single((await Preview(p, 1)).Items);

        var note = await _client.PostAsJsonAsync($"/api/projects/{p}/schedule/tasks/{t.Id}/comments", new CommentRequest(CommentKind.Note, "Sem evolução: aguardando o acesso ao ambiente do cliente.", null), J);
        Assert.True(note.IsSuccessStatusCode);
        Assert.Empty((await Preview(p, 1)).Items);
    }

    [Fact]
    public async Task WithoutEvolution_ARegisteredImpediment_JustifiesIt()
    {
        var p = await NewProjectAsync();
        var t = await AddTaskAsync(p);
        _clock.Now = At(20);
        Assert.Single((await Preview(p, 1)).Items);

        var impact = await _client.PostAsJsonAsync($"/api/projects/{p}/schedule/tasks/{t.Id}/impacts", new ImpactRequest(ImpactCategory.ClientApproval, ImpactSeverity.High, "Cliente ainda não liberou o acesso", 3), J);
        Assert.True(impact.IsSuccessStatusCode);
        Assert.Empty((await Preview(p, 1)).Items);
    }

    [Fact]
    public async Task TheTaskNotesField_CountsAsAnAnnotation()
    {
        var p = await NewProjectAsync();
        var t = await AddTaskAsync(p);
        _clock.Now = At(20);
        await EditTask(p, t, notes: "Bloqueada: falta definição de requisito");
        Assert.Empty((await Preview(p, 1)).Items);
    }

    [Fact]
    public async Task PlanningEdits_AreNotFollowUp()
    {
        var p = await NewProjectAsync();
        var t = await AddTaskAsync(p);
        _clock.Now = At(20);
        await EditTask(p, t, name: "Integrar gateway v2", duration: 6);   // renomear e mudar a duração não é acompanhar
        Assert.Single((await Preview(p, 1)).Items);
    }

    [Fact]
    public async Task CompletedTasks_AndTheirIdleTime_AreNotReported_AndTheLimitIsRespected()
    {
        var p = await NewProjectAsync();
        var a = await AddTaskAsync(p, "Concluída");
        await AddTaskAsync(p, "Parada");
        _clock.Now = At(22);                                   // quinta: 3 dias úteis desde segunda
        await EditTask(p, a, percent: 100);
        _clock.Now = At(26);                                   // segunda seguinte
        var one = await Preview(p, 1);
        Assert.Equal(["Parada"], one.Items.Select(i => i.Name));
        Assert.Equal(5, one.Items[0].IdleWorkdays);
        Assert.Empty((await Preview(p, 6)).Items);
    }

    [Fact]
    public async Task WeekendDoesNotCountAsIdleTime()
    {
        var p = await NewProjectAsync();
        _clock.Now = At(23);                                   // sexta
        await AddTaskAsync(p);
        _clock.Now = At(25);                                   // domingo
        Assert.Empty((await Preview(p, 1)).Items);
        _clock.Now = At(26);                                   // segunda
        Assert.Equal(1, Assert.Single((await Preview(p, 1)).Items).IdleWorkdays);
    }

    [Fact]
    public async Task Preview_UsesTheSavedLimit_ValidatesTheQuery_AndNeedsAnExistingProject()
    {
        var p = await NewProjectAsync();
        await AddTaskAsync(p);
        _clock.Now = At(21);                                   // 2 dias úteis sem atualização
        await Save(p, 3);
        Assert.Equal(3, (await Preview(p)).Days);              // sem "days", vale o salvo
        Assert.Empty((await Preview(p)).Items);
        Assert.Single((await Preview(p, 2)).Items);            // simulação com outro limite

        Assert.Equal(HttpStatusCode.BadRequest, (await _client.GetAsync($"{Settings(p)}/task-updates?days=0")).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await _client.GetAsync($"{Settings(p)}/task-updates?days=31")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await _client.GetAsync($"{Settings(Guid.NewGuid())}/task-updates")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await _factory.CreateClient().GetAsync($"{Settings(p)}/task-updates")).StatusCode);
    }

    // ---------- sino de alertas ----------

    [Fact]
    public async Task Alerts_IncludeTheTasksWithoutUpdate_OnlyWhenTheProjectTurnedItOn()
    {
        var p = await NewProjectAsync();
        await AddTaskAsync(p);
        _clock.Now = At(21);

        var off = (await _client.GetFromJsonAsync<AlertsResponse>($"/api/alerts?projectId={p}", J))!;
        Assert.DoesNotContain(off.Items, a => a.Kind == AlertKind.TaskNoUpdate);
        Assert.Equal(0, off.NoUpdate);

        await Save(p, 1);
        var on = (await _client.GetFromJsonAsync<AlertsResponse>($"/api/alerts?projectId={p}", J))!;
        var a = Assert.Single(on.Items, x => x.Kind == AlertKind.TaskNoUpdate);
        Assert.Equal(("Integrar gateway", 2), (a.TaskName, a.Days));
        Assert.Equal(1, on.NoUpdate);

        var all = (await _client.GetFromJsonAsync<AlertsResponse>("/api/alerts", J))!;
        Assert.Contains(all.Items, x => x.ProjectId == p && x.Kind == AlertKind.TaskNoUpdate);
    }

    // ---------- lembrete por e-mail ----------

    private async Task GroupAsync(Guid project, params NotificationCategory[] cats)
        => await _client.PostAsJsonAsync($"/api/projects/{project}/notifications/groups", new NotificationGroupRequest("Gestores", "d", true, cats, [new("Ana", "ana@x.com")]), J);

    private async Task<TaskUpdateReminderResult> SendNow(Guid p)
        => (await (await _client.PostAsync($"{Settings(p)}/task-updates/send", null)).Content.ReadFromJsonAsync<TaskUpdateReminderResult>(J))!;

    private async Task<int> RunDueAsync(DateTime nowUtc, int hour = 11)
    {
        using var scope = _factory.Services.CreateScope();
        return await scope.ServiceProvider.GetRequiredService<ITaskUpdateReminderService>().RunDueAsync(nowUtc, hour);
    }

    [Fact]
    public async Task SendNow_EmailsTheGroupsWithTheTasksAndWhatToDo()
    {
        var p = await NewProjectAsync();
        await GroupAsync(p, NotificationCategory.Tasks);
        await AddTaskAsync(p);
        _clock.Now = At(20);

        var result = await SendNow(p);
        Assert.Equal((1, false, 1, 1), (result.Tasks, result.Skipped, result.Recipients, result.Delivered));
        var mail = Assert.Single(_email.Sent.Where(s => s.Message.To == "ana@x.com" && s.Message.Subject.Contains("sem atualização"))).Message;
        Assert.Contains("1 atividade sem atualização", mail.Subject);
        Assert.Contains("#1 Integrar gateway", mail.TextBody);
        Assert.Contains("nunca atualizada", mail.TextBody);
        Assert.Contains("sem atualização há 1 dia útil", mail.TextBody);
        Assert.Contains("anotação com o motivo ou o impedimento", mail.TextBody);
    }

    [Fact]
    public async Task SendNow_WithNothingPending_SendsNothing()
    {
        var p = await NewProjectAsync();
        await GroupAsync(p, NotificationCategory.Tasks);
        var before = _email.Sent.Count;
        var result = await SendNow(p);
        Assert.True(result.Skipped);
        Assert.Contains("Nenhuma atividade", result.SkipReason);
        Assert.Equal(before, _email.Sent.Count);
    }

    [Fact]
    public async Task SendNow_ExplainsWhenNoGroupReceivesTasks()
    {
        var p = await NewProjectAsync();
        await GroupAsync(p, NotificationCategory.Financial);
        await AddTaskAsync(p);
        _clock.Now = At(20);
        var result = await SendNow(p);
        Assert.True(result.Skipped);
        Assert.Contains("Nenhum grupo", result.SkipReason);
    }

    private async Task<string> NameOf(Guid p) => (await _client.GetFromJsonAsync<ProjectNotificationSettingsResponse>(Settings(p), J))!.ProjectName;

    /// <summary>Lembretes deste projeto (o banco é compartilhado entre os testes da classe, então não dá para contar os de todos).</summary>
    private int Reminders(string projectName)
        => _email.Sent.Count(s => s.Message.Subject.StartsWith($"[{projectName}]") && s.Message.Subject.Contains("sem atualização de acompanhamento"));

    [Fact]
    public async Task DailyReminder_SendsOncePerWorkday_AfterTheSendHour_OnlyForProjectsThatTurnedItOn()
    {
        var on = await NewProjectAsync();
        var off = await NewProjectAsync();
        foreach (var p in new[] { on, off }) { await GroupAsync(p, NotificationCategory.Tasks); await AddTaskAsync(p); }
        await Save(on, 1);
        var (onName, offName) = (await NameOf(on), await NameOf(off));
        _clock.Now = At(21, 9);                                  // quarta

        await RunDueAsync(At(21, 8));                            // antes do horário de envio: nada
        Assert.Equal(0, Reminders(onName));

        await RunDueAsync(At(21, 12));                           // depois do horário: sai
        Assert.Equal(1, Reminders(onName));
        Assert.Equal(0, Reminders(offName));                     // quem não ligou não recebe

        await RunDueAsync(At(21, 15));                           // no mesmo dia não repete
        Assert.Equal(1, Reminders(onName));

        await RunDueAsync(At(22, 12));                           // no dia seguinte sai de novo
        Assert.Equal(2, Reminders(onName));
        Assert.Equal(new DateOnly(2026, 10, 22), (await _client.GetFromJsonAsync<ProjectNotificationSettingsResponse>(Settings(on), J))!.LastTaskUpdateReminderOn);
        Assert.Null((await _client.GetFromJsonAsync<ProjectNotificationSettingsResponse>(Settings(off), J))!.LastTaskUpdateReminderOn);
    }

    [Fact]
    public async Task DailyReminder_SkipsWeekends_HonoursThePause_AndStopsWhenTheTaskIsUpdated()
    {
        var p = await NewProjectAsync();
        await GroupAsync(p, NotificationCategory.Tasks);
        var t = await AddTaskAsync(p);
        await Save(p, 1);
        var name = await NameOf(p);
        _clock.Now = At(23);                                      // sexta

        await RunDueAsync(At(24, 12));                            // sábado
        await RunDueAsync(At(25, 12));                            // domingo
        Assert.Equal(0, Reminders(name));

        await Save(p, 1, email: false);                           // projeto pausado: não envia e não "gasta" o lembrete do dia
        await RunDueAsync(At(23, 12));
        Assert.Equal(0, Reminders(name));
        Assert.Null((await _client.GetFromJsonAsync<ProjectNotificationSettingsResponse>(Settings(p), J))!.LastTaskUpdateReminderOn);

        await Save(p, 1);                                         // reativado: ainda não foi enviado hoje, então sai
        await RunDueAsync(At(23, 13));
        Assert.Equal(1, Reminders(name));

        _clock.Now = At(26);                                      // segunda
        await EditTask(p, t, percent: 50);                        // atualizada hoje: nada a lembrar
        await RunDueAsync(At(26, 12));
        Assert.Equal(1, Reminders(name));
    }

    [Fact]
    public async Task ChangingTheRule_RestartsTheDailyControl_SoTodaysReminderCanGoOutAgain()
    {
        var p = await NewProjectAsync();
        await GroupAsync(p, NotificationCategory.Tasks);
        await AddTaskAsync(p);
        await Save(p, 1);
        var name = await NameOf(p);
        _clock.Now = At(21);

        await RunDueAsync(At(21, 12));
        Assert.Equal(1, Reminders(name));
        await Save(p, 2);                                         // regra nova (2 dias úteis): hoje a tarefa tem 2, então vale de novo
        await RunDueAsync(At(21, 13));
        Assert.Equal(2, Reminders(name));
    }
}
