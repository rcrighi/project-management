using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using Kronyx.Application.Alerts;
using Kronyx.Application.Notifications;
using Kronyx.Application.Projects;
using Kronyx.Application.Schedules;
using Kronyx.Domain.Notifications;
using Kronyx.Domain.Projects;
using Kronyx.Domain.Settings;
using Microsoft.Extensions.DependencyInjection;

namespace Kronyx.Tests.Api;

public class ProjectNotificationSettingsApiTests : IClassFixture<ApiFactory>
{
    private static readonly JsonSerializerOptions J = new(JsonSerializerDefaults.Web) { Converters = { new JsonStringEnumConverter() } };
    private readonly RecordingEmailSender _email = new();
    private readonly HttpClient _client;
    private readonly HttpClient _anonymous;
    private static readonly NotificationCategory[] All = Enum.GetValues<NotificationCategory>();

    public ProjectNotificationSettingsApiTests(ApiFactory factory)
    {
        var f = factory.WithWebHostBuilder(b =>
        {
            b.UseSetting("Notifications:BatchSeconds", "0.05");
            b.ConfigureServices(s =>
            {
                foreach (var d in s.Where(d => d.ServiceType == typeof(IEmailSender)).ToList()) s.Remove(d);
                s.AddSingleton<IEmailSender>(_email);
            });
        });
        _anonymous = f.CreateClient();
        _client = f.CreateClient();
        var login = _client.PostAsJsonAsync("/api/auth/login", new Kronyx.Application.Auth.LoginRequest("admin", "admin123")).GetAwaiter().GetResult();
        _client.DefaultRequestHeaders.Authorization = new("Bearer", login.Content.ReadFromJsonAsync<Kronyx.Application.Auth.LoginResponse>().GetAwaiter().GetResult()!.Token);
        _client.PutAsJsonAsync("/api/settings/notifications", new NotificationSettingsRequest(true, "smtp.teste.com", 587, SmtpSecurity.StartTls, "u", "senha", false, "Kronyx", "robo@teste.com"), J).GetAwaiter().GetResult();
    }

    private async Task<Guid> NewProjectAsync(ProjectStatus status = ProjectStatus.InProgress)
        => (await (await _client.PostAsJsonAsync("/api/projects", new ProjectRequest("Config " + Guid.NewGuid().ToString("N")[..6], ProjectType.Web, "1.0", status, null), J)).Content.ReadFromJsonAsync<ProjectResponse>(J))!.Id;

    private string Url(Guid p) => $"/api/projects/{p}/notification-settings";

    private Task<HttpResponseMessage> Save(Guid p, bool email = true, NotificationCategory[]? categories = null, int? soon = null, int? stale = null)
        => _client.PutAsJsonAsync(Url(p), new ProjectNotificationSettingsRequest(email, categories ?? All, soon, stale), J);

    private async Task<Guid> GroupAsync(Guid project, params NotificationCategory[] cats)
    {
        var r = await _client.PostAsJsonAsync($"/api/projects/{project}/notifications/groups", new NotificationGroupRequest("Gestores", "d", true, cats, [new("Ana", "ana@x.com")]), J);
        return (await r.Content.ReadFromJsonAsync<NotificationGroupResponse>(J))!.Id;
    }

    private async Task EditTaskAsync(Guid project, string name, int percent)
    {
        var s = (await (await _client.PostAsJsonAsync($"/api/projects/{project}/schedule/tasks", new AddTaskRequest("Integrar", null, 2), J)).Content.ReadFromJsonAsync<ScheduleResponse>(J))!;
        var t = s.Tasks[^1];
        await _client.PutAsJsonAsync($"/api/projects/{project}/schedule/tasks/{t.Id}", new UpdateTaskRequest(name, 2, t.Start, percent, "Ana", "", []), J);
    }

    private static async Task<bool> WaitAsync(Func<bool> condition, int ms = 4000)
    {
        for (var i = 0; i < ms / 25; i++) { if (condition()) return true; await Task.Delay(25); }
        return condition();
    }

    // ---------- API ----------

    [Fact]
    public async Task RequiresToken_AndProjectMustExist()
    {
        Assert.Equal(HttpStatusCode.Unauthorized, (await _anonymous.GetAsync(Url(Guid.NewGuid()))).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await _client.GetAsync(Url(Guid.NewGuid()))).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await Save(Guid.NewGuid())).StatusCode);
    }

    [Fact]
    public async Task NeverSaved_ReturnsTheDefaults()
    {
        var s = (await _client.GetFromJsonAsync<ProjectNotificationSettingsResponse>(Url(await NewProjectAsync()), J))!;
        Assert.True(s.IsDefault);
        Assert.True(s.EmailEnabled);
        Assert.Equal(All.Length, s.Categories.Count);
        Assert.Null(s.DueSoonDays);
        Assert.Null(s.StaleDays);
        Assert.Equal((3, 7), (s.DefaultDueSoonDays, s.DefaultStaleDays));
        Assert.Null(s.UpdatedAt);
        Assert.StartsWith("Config ", s.ProjectName);
    }

    [Fact]
    public async Task Save_IsPersisted_DeduplicatesCategories_AndCanBeUpdated()
    {
        var p = await NewProjectAsync();
        var saved = (await (await Save(p, false, [NotificationCategory.Tasks, NotificationCategory.Tasks, NotificationCategory.Financial], 5, 14)).Content.ReadFromJsonAsync<ProjectNotificationSettingsResponse>(J))!;
        Assert.False(saved.IsDefault);
        Assert.False(saved.EmailEnabled);
        Assert.Equal([NotificationCategory.Tasks, NotificationCategory.Financial], saved.Categories);
        Assert.Equal((5, 14), (saved.DueSoonDays, saved.StaleDays));

        var again = (await _client.GetFromJsonAsync<ProjectNotificationSettingsResponse>(Url(p), J))!;
        Assert.Equal(saved.Categories, again.Categories);
        Assert.NotNull(again.UpdatedAt);

        var reset = (await (await Save(p, true, All, null, null)).Content.ReadFromJsonAsync<ProjectNotificationSettingsResponse>(J))!;
        Assert.True(reset.EmailEnabled);
        Assert.Null(reset.DueSoonDays);
        Assert.Equal(All.Length, reset.Categories.Count);
    }

    [Fact]
    public async Task Settings_BelongToTheirOwnProject()
    {
        var a = await NewProjectAsync();
        var b = await NewProjectAsync();
        await Save(a, false, [NotificationCategory.Schedule], 10, 20);
        var other = (await _client.GetFromJsonAsync<ProjectNotificationSettingsResponse>(Url(b), J))!;
        Assert.True(other.IsDefault);
        Assert.True(other.EmailEnabled);
    }

    [Theory]
    [InlineData(-1, null)]
    [InlineData(31, null)]
    [InlineData(null, 0)]
    [InlineData(null, 366)]
    public async Task Limits_AreValidated(int? soon, int? stale)
        => Assert.Equal(HttpStatusCode.BadRequest, (await Save(await NewProjectAsync(), true, All, soon, stale)).StatusCode);

    [Fact]
    public async Task Limits_AcceptTheBoundaries()
    {
        var p = await NewProjectAsync();
        Assert.Equal(HttpStatusCode.OK, (await Save(p, true, All, 0, 1)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await Save(p, true, All, 30, 365)).StatusCode);
    }

    [Fact]
    public async Task InvalidCategory_IsRejected()
    {
        var response = await _client.PutAsync(Url(await NewProjectAsync()), new StringContent("""{"emailEnabled":true,"categories":["Inexistente"],"dueSoonDays":null,"staleDays":null}""", System.Text.Encoding.UTF8, "application/json"));
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    // ---------- efeito no envio de e-mails ----------

    [Fact]
    public async Task ByDefault_TaskEditsAreEmailed()
    {
        var p = await NewProjectAsync();
        await GroupAsync(p, NotificationCategory.Tasks);
        await EditTaskAsync(p, "Integrar gateway", 40);
        Assert.True(await WaitAsync(() => _email.Sent.Any(s => s.Message.To == "ana@x.com")));
    }

    [Fact]
    public async Task PausedProject_SendsNoGroupEmails()
    {
        var p = await NewProjectAsync();
        await GroupAsync(p, NotificationCategory.Tasks, NotificationCategory.Schedule);
        await Save(p, email: false);
        var before = _email.Sent.Count;
        await EditTaskAsync(p, "Integrar gateway", 40);
        await Task.Delay(700);
        Assert.Equal(before, _email.Sent.Count);
    }

    [Fact]
    public async Task DisabledCategory_IsNotEmailed_ButOthersStill_Are()
    {
        var p = await NewProjectAsync();
        await GroupAsync(p, NotificationCategory.Tasks, NotificationCategory.Financial);
        await Save(p, true, All.Where(c => c != NotificationCategory.Tasks).ToArray());

        await EditTaskAsync(p, "Integrar gateway", 40); // gera "Cronograma" (tarefa criada) e "Tarefas" (edição)
        await _client.PostAsJsonAsync($"/api/projects/{p}/resources", new { name = "Ana", role = "Dev", hourlyRate = 100 }, J);
        await _client.PutAsJsonAsync($"/api/projects/{p}", new ProjectRequest("Renomeado " + Guid.NewGuid().ToString("N")[..4], ProjectType.Web, "1.0", ProjectStatus.InProgress, null, 5000, 9000), J);
        Assert.True(await WaitAsync(() => _email.Sent.Any(s => s.Message.To == "ana@x.com" && s.Message.TextBody.Contains("Valor planejado"))));
        Assert.DoesNotContain(_email.Sent, s => s.Message.Subject.Contains("Tarefas:"));
    }

    [Fact]
    public async Task GroupTestEmail_IsNotBlockedByThePause()
    {
        var p = await NewProjectAsync();
        var g = await GroupAsync(p, NotificationCategory.Tasks);
        await Save(p, email: false);
        var before = _email.Sent.Count;
        var result = (await (await _client.PostAsync($"/api/projects/{p}/notifications/groups/{g}/test", null)).Content.ReadFromJsonAsync<GroupTestResponse>(J))!;
        Assert.True(result.Delivered >= 1);
        Assert.True(_email.Sent.Count > before);
    }

    // ---------- efeito nos alertas de prazo ----------

    private async Task<DateOnly> AddTaskFinishingLaterAsync(Guid project)
    {
        var add = await _client.PostAsJsonAsync($"/api/projects/{project}/schedule/tasks", new AddTaskRequest("Entrega futura", null, 1), J);
        var t = (await add.Content.ReadFromJsonAsync<ScheduleResponse>(J))!.Tasks[^1];
        var start = DateOnly.FromDateTime(DateTime.UtcNow).AddDays(12);
        var update = await _client.PutAsJsonAsync($"/api/projects/{project}/schedule/tasks/{t.Id}", new UpdateTaskRequest("Entrega futura", 1, start, 0, null, null, null), J);
        return (await update.Content.ReadFromJsonAsync<ScheduleResponse>(J))!.Tasks.Single(x => x.Id == t.Id).Finish;
    }

    [Fact]
    public async Task DueSoonWindow_OfTheProject_ChangesItsOwnAlerts_OverridingTheQuery()
    {
        var p = await NewProjectAsync();
        var other = await NewProjectAsync();
        await AddTaskFinishingLaterAsync(p);
        await AddTaskFinishingLaterAsync(other);

        Assert.DoesNotContain((await _client.GetFromJsonAsync<AlertsResponse>($"/api/alerts?projectId={p}", J))!.Items, a => a.Kind == Kronyx.Domain.Alerts.AlertKind.TaskDueSoon);

        await Save(p, true, All, soon: 30);
        var mine = (await _client.GetFromJsonAsync<AlertsResponse>($"/api/alerts?projectId={p}&dueSoonDays=1", J))!; // o limite do projeto vence o da consulta
        Assert.Contains(mine.Items, a => a.Kind == Kronyx.Domain.Alerts.AlertKind.TaskDueSoon && a.ProjectId == p);

        var all = (await _client.GetFromJsonAsync<AlertsResponse>("/api/alerts", J))!;
        Assert.Contains(all.Items, a => a.ProjectId == p && a.Kind == Kronyx.Domain.Alerts.AlertKind.TaskDueSoon);
        Assert.DoesNotContain(all.Items, a => a.ProjectId == other && a.Kind == Kronyx.Domain.Alerts.AlertKind.TaskDueSoon); // outro projeto não muda
    }
}

public class ProjectNotificationSettingsDomainTests
{
    private static readonly DateTime Now = new(2026, 10, 18, 12, 0, 0, DateTimeKind.Utc);

    [Fact]
    public void Emits_RequiresTheSwitchAndTheCategory()
    {
        var s = ProjectNotificationSettings.Create(Guid.NewGuid(), true, [NotificationCategory.Tasks], null, null, Now);
        Assert.True(s.Emits(NotificationCategory.Tasks));
        Assert.False(s.Emits(NotificationCategory.Financial));
        s.Update(false, [NotificationCategory.Tasks], null, null, Now);
        Assert.False(s.Emits(NotificationCategory.Tasks));
        Assert.True(s.Enables(NotificationCategory.Tasks)); // a escolha de tipos é guardada mesmo com o envio pausado
    }

    [Fact]
    public void AllMask_CoversEveryCategory()
    {
        var s = ProjectNotificationSettings.Create(Guid.NewGuid(), true, Enum.GetValues<NotificationCategory>(), null, null, Now);
        Assert.Equal(ProjectNotificationSettings.AllMask, s.EnabledMask);
        Assert.Equal(Enum.GetValues<NotificationCategory>().Length, s.EnabledCategories.Count);
    }
}
