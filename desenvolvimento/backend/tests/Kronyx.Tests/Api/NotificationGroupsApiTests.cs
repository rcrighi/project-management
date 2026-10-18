using System.Collections.Concurrent;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using Kronyx.Application.Expenses;
using Kronyx.Application.Notifications;
using Kronyx.Application.Projects;
using Kronyx.Application.Resources;
using Kronyx.Application.Schedules;
using Kronyx.Domain.Expenses;
using Kronyx.Domain.Notifications;
using Kronyx.Domain.Projects;
using Kronyx.Domain.Settings;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;

namespace Kronyx.Tests.Api;

public class RecordingEmailSender : IEmailSender
{
    public ConcurrentQueue<(SmtpAccount Account, EmailMessage Message)> Sent { get; } = new();
    public string? Fail { get; set; }
    public Task SendAsync(SmtpAccount account, EmailMessage message, CancellationToken ct = default)
    {
        if (Fail is not null) return Task.FromException(new EmailSendException(Fail));
        Sent.Enqueue((account, message));
        return Task.CompletedTask;
    }
    public IEnumerable<string> To => Sent.Select(s => s.Message.To);
}

public class NotificationGroupsApiTests : IClassFixture<ApiFactory>
{
    private static readonly JsonSerializerOptions J = new(JsonSerializerDefaults.Web) { Converters = { new JsonStringEnumConverter() } };
    private static readonly DateOnly Day = new(2026, 10, 19);
    private readonly RecordingEmailSender _email = new();
    private readonly HttpClient _client;
    private readonly HttpClient _anonymous;

    public NotificationGroupsApiTests(ApiFactory factory)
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
    }

    private async Task EnableSmtpAsync(bool enabled = true)
        => await _client.PutAsJsonAsync("/api/settings/notifications", new NotificationSettingsRequest(enabled, "smtp.teste.com", 587, SmtpSecurity.StartTls, "u", "senha", false, "Kronyx", "robo@teste.com"), J);

    private async Task<Guid> NewProjectAsync(string name = "Portal")
        => (await (await _client.PostAsJsonAsync("/api/projects", new ProjectRequest(name + " " + Guid.NewGuid().ToString("N")[..5], ProjectType.Web, "1.0", ProjectStatus.Planned, null), J)).Content.ReadFromJsonAsync<ProjectResponse>(J))!.Id;

    private static NotificationGroupRequest Group(string name, NotificationCategory[] cats, string[] emails, bool active = true)
        => new(name, "desc", active, cats, emails.Select(e => new RecipientDto(e.Split('@')[0], e)).ToList());

    private Task<HttpResponseMessage> Post(Guid project, NotificationGroupRequest r) => _client.PostAsJsonAsync($"/api/projects/{project}/notifications/groups", r, J);

    private async Task<ScheduleResponse> AddTaskAsync(Guid project, string name = "Modelar banco")
    {
        var s = (await (await _client.PostAsJsonAsync($"/api/projects/{project}/schedule/tasks", new AddTaskRequest(name, null, 2), J)).Content.ReadFromJsonAsync<ScheduleResponse>(J))!;
        return s;
    }

    private static async Task<bool> WaitAsync(Func<bool> condition, int ms = 5000)
    {
        for (var i = 0; i < ms / 25; i++) { if (condition()) return true; await Task.Delay(25); }
        return condition();
    }

    // ---------- CRUD ----------

    [Fact]
    public async Task RequiresToken_AndProjectMustExist()
    {
        Assert.Equal(HttpStatusCode.Unauthorized, (await _anonymous.GetAsync($"/api/projects/{Guid.NewGuid()}/notifications/groups")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await _client.GetAsync($"/api/projects/{Guid.NewGuid()}/notifications/groups")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await Post(Guid.NewGuid(), Group("G", [NotificationCategory.Tasks], []))).StatusCode);
    }

    [Fact]
    public async Task Crud_FullFlow_NormalizesAndDeduplicatesMembers()
    {
        var project = await NewProjectAsync();
        var created = await Post(project, new("Diretoria", "Quem decide", true, [NotificationCategory.Financial, NotificationCategory.Financial, NotificationCategory.Schedule],
            [new("Ana", "ANA@Empresa.com"), new("Ana de novo", "ana@empresa.com"), new(null, "bia@empresa.com")]));
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        var g = (await created.Content.ReadFromJsonAsync<NotificationGroupResponse>(J))!;
        Assert.Equal(2, g.Members.Count);
        Assert.Equal("ana@empresa.com", g.Members[0].Email);
        Assert.Equal([NotificationCategory.Schedule, NotificationCategory.Financial], g.Categories);

        var put = await _client.PutAsJsonAsync($"/api/projects/{project}/notifications/groups/{g.Id}", Group("Diretoria", [NotificationCategory.Tasks], ["x@y.com"], active: false), J);
        var updated = (await put.Content.ReadFromJsonAsync<NotificationGroupResponse>(J))!;
        Assert.False(updated.Active);
        Assert.Equal([NotificationCategory.Tasks], updated.Categories);
        Assert.Single(updated.Members);

        var list = (await _client.GetFromJsonAsync<NotificationGroupsResponse>($"/api/projects/{project}/notifications/groups", J))!;
        Assert.Single(list.Groups);
        Assert.Equal(HttpStatusCode.NoContent, (await _client.DeleteAsync($"/api/projects/{project}/notifications/groups/{g.Id}")).StatusCode);
        Assert.Empty((await _client.GetFromJsonAsync<NotificationGroupsResponse>($"/api/projects/{project}/notifications/groups", J))!.Groups);
    }

    [Fact]
    public async Task Validation_RejectsInvalidGroups()
    {
        var project = await NewProjectAsync();
        Assert.Equal(HttpStatusCode.BadRequest, (await Post(project, Group(" ", [NotificationCategory.Tasks], []))).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await Post(project, Group("Sem tipos", [], ["a@b.com"]))).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await Post(project, Group("E-mail", [NotificationCategory.Tasks], ["sem-arroba"]))).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await Post(project, Group("Muitos", [NotificationCategory.Tasks], Enumerable.Range(0, 51).Select(i => $"p{i}@x.com").ToArray()))).StatusCode);
    }

    [Fact]
    public async Task DuplicateName_InTheSameProject_ReturnsConflict_ButOtherProjectsMayReuseIt()
    {
        var a = await NewProjectAsync();
        var b = await NewProjectAsync();
        await Post(a, Group("Gestores", [NotificationCategory.Tasks], []));

        Assert.Equal(HttpStatusCode.Conflict, (await Post(a, Group("GESTORES", [NotificationCategory.Tasks], []))).StatusCode);
        Assert.Equal(HttpStatusCode.Created, (await Post(b, Group("Gestores", [NotificationCategory.Tasks], []))).StatusCode);
        Assert.Empty((await _client.GetFromJsonAsync<NotificationGroupsResponse>($"/api/projects/{b}/notifications/groups", J))!.Groups.Where(g => g.Name != "Gestores"));
    }

    [Fact]
    public async Task EmailEnabledFlag_FollowsTheSystemSmtpAccount()
    {
        var project = await NewProjectAsync();
        await EnableSmtpAsync(false);
        Assert.False((await _client.GetFromJsonAsync<NotificationGroupsResponse>($"/api/projects/{project}/notifications/groups", J))!.EmailEnabled);
        await EnableSmtpAsync();
        Assert.True((await _client.GetFromJsonAsync<NotificationGroupsResponse>($"/api/projects/{project}/notifications/groups", J))!.EmailEnabled);
    }

    // ---------- envio ----------

    [Fact]
    public async Task TaskEdit_NotifiesOnlyGroupsThatSubscribedToTasks()
    {
        await EnableSmtpAsync();
        var project = await NewProjectAsync("Notifica tarefas");
        await Post(project, Group("Tarefas", [NotificationCategory.Tasks], ["dev@x.com", "qa@x.com"]));
        await Post(project, Group("Financeiro", [NotificationCategory.Financial], ["cfo@x.com"]));
        await Post(project, Group("Pausado", [NotificationCategory.Tasks], ["off@x.com"], active: false));
        var task = (await AddTaskAsync(project)).Tasks[0];
        _email.Sent.Clear();

        await _client.PutAsJsonAsync($"/api/projects/{project}/schedule/tasks/{task.Id}", new UpdateTaskRequest("Modelar banco v2", 2, task.Start, 50, "Ana", "", []), J);

        Assert.True(await WaitAsync(() => _email.Sent.Count >= 2));
        await Task.Delay(300);
        Assert.Equal(["dev@x.com", "qa@x.com"], _email.To.OrderBy(x => x).ToArray());
        var msg = _email.Sent.First().Message;
        Assert.Contains("Tarefas", msg.Subject);
        Assert.Contains("Modelar banco v2", msg.TextBody);
        Assert.Contains("% concluído", msg.TextBody);
        Assert.Contains("admin", msg.TextBody);
    }

    [Fact]
    public async Task ScheduleDateChange_GoesToScheduleSubscribers_NotToTaskSubscribers()
    {
        await EnableSmtpAsync();
        var project = await NewProjectAsync("Notifica cronograma");
        await Post(project, Group("Cronograma", [NotificationCategory.Schedule], ["pm@x.com"]));
        await Post(project, Group("Tarefas", [NotificationCategory.Tasks], ["dev@x.com"]));
        var task = (await AddTaskAsync(project)).Tasks[0];
        // o aviso de "nova tarefa" é enviado em lote (assíncrono): espera chegar antes de limpar, senão vaza para o assert
        Assert.True(await WaitAsync(() => _email.Sent.Any(s => s.Message.TextBody.Contains(task.Name))));
        await Task.Delay(300);
        _email.Sent.Clear();

        await _client.PutAsJsonAsync($"/api/projects/{project}/schedule/tasks/{task.Id}", new UpdateTaskRequest(task.Name, 6, task.Start, 0, "", "", []), J); // só a duração muda

        Assert.True(await WaitAsync(() => _email.Sent.Any(s => s.Message.TextBody.Contains("duração"))));
        await Task.Delay(300);
        Assert.Equal(["pm@x.com"], _email.To.ToArray());
    }

    [Fact]
    public async Task NewTask_NotifiesScheduleSubscribers()
    {
        await EnableSmtpAsync();
        var project = await NewProjectAsync("Notifica nova tarefa");
        await Post(project, Group("Cronograma", [NotificationCategory.Schedule], ["pm@x.com"]));

        await AddTaskAsync(project, "Integrar gateway");

        Assert.True(await WaitAsync(() => _email.Sent.Any(s => s.Message.TextBody.Contains("Integrar gateway"))));
    }

    [Fact]
    public async Task Financial_Expenses_Values_AndHourlyRate_NotifyFinancialSubscribers()
    {
        await EnableSmtpAsync();
        var project = await NewProjectAsync("Notifica financeiro");
        await Post(project, Group("Financeiro", [NotificationCategory.Financial], ["cfo@x.com"]));
        await Post(project, Group("Recursos", [NotificationCategory.Resources], ["rh@x.com"]));
        _email.Sent.Clear();

        await _client.PostAsJsonAsync($"/api/projects/{project}/expenses", new ExpenseRequest("Servidor", ExpenseNature.Capex, ExpenseBehavior.Fixed, 5000m, 1, null, Day, ExpenseStatus.Planned, null), J);
        Assert.True(await WaitAsync(() => _email.Sent.Any(s => s.Message.TextBody.Contains("Servidor"))));
        Assert.Equal("cfo@x.com", _email.Sent.First(s => s.Message.TextBody.Contains("Servidor")).Message.To);

        var res = (await (await _client.PostAsJsonAsync($"/api/projects/{project}/resources", new ResourceRequest("Ana", "Dev", 100m), J)).Content.ReadFromJsonAsync<ResourceResponse>(J))!;
        Assert.True(await WaitAsync(() => _email.Sent.Any(s => s.Message.To == "rh@x.com" && s.Message.TextBody.Contains("Ana"))));

        await _client.PutAsJsonAsync($"/api/projects/{project}/resources/{res.Id}", new ResourceRequest("Ana", "Dev", 150m), J);
        Assert.True(await WaitAsync(() => _email.Sent.Any(s => s.Message.To == "cfo@x.com" && s.Message.TextBody.Contains("valor/hora") || s.Message.To == "cfo@x.com" && s.Message.TextBody.Contains("/h"))));

        await _client.PutAsJsonAsync($"/api/projects/{project}", new ProjectRequest("Notifica financeiro", ProjectType.Web, "1.0", ProjectStatus.Planned, null, 90000m, 200000m), J);
        Assert.True(await WaitAsync(() => _email.Sent.Any(s => s.Message.To == "cfo@x.com" && s.Message.TextBody.Contains("Valor planejado"))));
    }

    [Fact]
    public async Task ProjectData_Impacts_AndDiary_AreDeliveredToTheirOwnSubscribers()
    {
        await EnableSmtpAsync();
        var project = await NewProjectAsync("Notifica outros");
        await Post(project, Group("Cadastro", [NotificationCategory.Project], ["a@x.com"]));
        await Post(project, Group("Impactos", [NotificationCategory.Impacts], ["b@x.com"]));
        await Post(project, Group("Diário", [NotificationCategory.Comments], ["c@x.com"]));
        var task = (await AddTaskAsync(project)).Tasks[0];
        _email.Sent.Clear();

        await _client.PutAsJsonAsync($"/api/projects/{project}", new ProjectRequest("Nome novo", ProjectType.Web, "2.0", ProjectStatus.InProgress, null), J);
        await _client.PostAsJsonAsync($"/api/projects/{project}/schedule/tasks/{task.Id}/impacts", new Kronyx.Application.Impacts.ImpactRequest(Kronyx.Domain.Impacts.ImpactCategory.ClientApproval, Kronyx.Domain.Impacts.ImpactSeverity.High, "Aguardando aprovação", 3), J);
        await _client.PostAsJsonAsync($"/api/projects/{project}/schedule/tasks/{task.Id}/comments", new Kronyx.Application.Comments.CommentRequest(Kronyx.Domain.Comments.CommentKind.Daily, "Reunião feita", null), J);

        Assert.True(await WaitAsync(() => _email.To.Distinct().Count() >= 3));
        await Task.Delay(300);
        Assert.Contains(_email.Sent, s => s.Message.To == "a@x.com" && s.Message.TextBody.Contains("Nome novo"));
        Assert.Contains(_email.Sent, s => s.Message.To == "b@x.com" && s.Message.TextBody.Contains("Aguardando aprovação"));
        Assert.Contains(_email.Sent, s => s.Message.To == "c@x.com" && s.Message.TextBody.Contains("Reunião feita"));
        Assert.DoesNotContain(_email.Sent, s => s.Message.To == "a@x.com" && s.Message.TextBody.Contains("Reunião"));
    }

    [Fact]
    public async Task NothingIsSent_WhenTheSystemEmailIsDisabled()
    {
        await EnableSmtpAsync(false);
        var project = await NewProjectAsync("Sem smtp");
        await Post(project, Group("Todos", Enum.GetValues<NotificationCategory>(), ["a@x.com"]));

        await AddTaskAsync(project);
        await Task.Delay(500);

        Assert.Empty(_email.Sent);
    }

    [Fact]
    public async Task BurstOfChanges_IsMergedIntoOneEmailPerGroup()
    {
        await EnableSmtpAsync();
        var project = await NewProjectAsync("Rajada");
        await Post(project, Group("Cronograma", [NotificationCategory.Schedule], ["pm@x.com"]));
        _email.Sent.Clear();

        await Task.WhenAll(Enumerable.Range(0, 5).Select(i => AddTaskAsync(project, $"Tarefa {i}")));

        Assert.True(await WaitAsync(() => _email.Sent.Count >= 1));
        await Task.Delay(500);
        Assert.InRange(_email.Sent.Count, 1, 3); // em vez de 5 e-mails
    }

    [Fact]
    public async Task GroupTest_SendsToAllMembers_ReportsFailures_AndIsLogged()
    {
        await EnableSmtpAsync();
        var project = await NewProjectAsync("Teste de grupo");
        var g = (await (await Post(project, Group("QA", [NotificationCategory.Tasks], ["a@x.com", "b@x.com"]))).Content.ReadFromJsonAsync<NotificationGroupResponse>(J))!;
        _email.Sent.Clear();

        var ok = (await (await _client.PostAsync($"/api/projects/{project}/notifications/groups/{g.Id}/test", null)).Content.ReadFromJsonAsync<GroupTestResponse>(J))!;
        Assert.True(ok.Sent);
        Assert.Equal(2, ok.Delivered);
        Assert.Equal(2, _email.Sent.Count);

        _email.Fail = "O servidor recusou o usuário ou a senha.";
        var fail = (await (await _client.PostAsync($"/api/projects/{project}/notifications/groups/{g.Id}/test", null)).Content.ReadFromJsonAsync<GroupTestResponse>(J))!;
        Assert.False(fail.Sent);
        Assert.Equal(2, fail.Failed);
        Assert.Contains("recusou", fail.Message);
        _email.Fail = null;

        var log = (await _client.GetFromJsonAsync<List<NotificationLogResponse>>($"/api/projects/{project}/notifications/log", J))!;
        Assert.Equal(2, log.Count);
        Assert.All(log, l => Assert.True(l.IsTest));
        Assert.Contains(log, l => l.Failed == 2 && l.Error.Contains("recusou"));
        Assert.Contains(log, l => l.Sent == 2);
    }

    [Fact]
    public async Task GroupTest_WithEmailDisabled_ExplainsWhy()
    {
        await EnableSmtpAsync(false);
        var project = await NewProjectAsync("Teste sem smtp");
        var g = (await (await Post(project, Group("QA", [NotificationCategory.Tasks], ["a@x.com"]))).Content.ReadFromJsonAsync<NotificationGroupResponse>(J))!;

        var r = (await (await _client.PostAsync($"/api/projects/{project}/notifications/groups/{g.Id}/test", null)).Content.ReadFromJsonAsync<GroupTestResponse>(J))!;

        Assert.False(r.Sent);
        Assert.Contains("desativado", r.Message);
    }

    [Fact]
    public async Task DeletingTheProject_RemovesItsGroups()
    {
        var project = await NewProjectAsync("Apagar");
        await Post(project, Group("G", [NotificationCategory.Tasks], ["a@x.com"]));

        Assert.Equal(HttpStatusCode.NoContent, (await _client.DeleteAsync($"/api/projects/{project}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await _client.GetAsync($"/api/projects/{project}/notifications/groups")).StatusCode);
    }
}
