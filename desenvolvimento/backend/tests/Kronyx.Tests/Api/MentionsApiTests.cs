using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using Kronyx.Application.Auth;
using Kronyx.Application.Comments;
using Kronyx.Application.Mentions;
using Kronyx.Application.Notifications;
using Kronyx.Application.Projects;
using Kronyx.Application.Schedules;
using Kronyx.Domain.Comments;
using Kronyx.Domain.Notifications;
using Kronyx.Domain.Projects;
using Kronyx.Domain.Users;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Kronyx.Tests.Api;

public class MentionsApiTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private static readonly JsonSerializerOptions J = new(JsonSerializerDefaults.Web) { Converters = { new JsonStringEnumConverter() } };
    private readonly HttpClient _admin = factory.CreateAuthenticatedClient();

    private async Task<HttpClient> UserClientAsync(string login)
    {
        using (var scope = factory.Services.CreateScope())
        {
            var users = scope.ServiceProvider.GetRequiredService<IUserRepository>();
            if (await users.GetByLoginAsync(login) is null)
            {
                await users.AddAsync(User.Create(login.ToUpperInvariant(), login, scope.ServiceProvider.GetRequiredService<IPasswordHasher>().Hash("senha123")));
                await users.SaveChangesAsync();
            }
        }
        var client = factory.CreateClient();
        var response = await client.PostAsJsonAsync("/api/auth/login", new LoginRequest(login, "senha123"));
        response.EnsureSuccessStatusCode();
        client.DefaultRequestHeaders.Authorization = new("Bearer", (await response.Content.ReadFromJsonAsync<LoginResponse>())!.Token);
        return client;
    }

    private async Task<string> CommentUrlAsync() => (await NewTaskAsync(_admin)).Url;

    private static async Task<(string Url, Guid Project)> NewTaskAsync(HttpClient client)
    {
        var p = await client.PostAsJsonAsync("/api/projects", new ProjectRequest("Menções", ProjectType.Web, "1.0", ProjectStatus.Planned, null), J);
        var projectId = (await p.Content.ReadFromJsonAsync<ProjectResponse>(J))!.Id;
        var s = await client.PostAsJsonAsync($"/api/projects/{projectId}/schedule/tasks", new AddTaskRequest("Tarefa", null, 3), J);
        return ($"/api/projects/{projectId}/schedule/tasks/{(await s.Content.ReadFromJsonAsync<ScheduleResponse>(J))!.Tasks[0].Id}/comments", projectId);
    }

    private sealed class CapturingPublisher : INotificationPublisher
    {
        public List<ProjectNotification> Sent { get; } = [];
        public void Publish(ProjectNotification notification) => Sent.Add(notification);
    }

    private static Task<UserNotificationsResponse> InboxAsync(HttpClient c) => c.GetFromJsonAsync<UserNotificationsResponse>("/api/me/notifications", J)!;

    [Fact]
    public async Task Endpoints_RequireToken()
    {
        Assert.Equal(HttpStatusCode.Unauthorized, (await factory.CreateClient().GetAsync("/api/me/notifications")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await factory.CreateClient().GetAsync($"/api/projects/{Guid.NewGuid()}/mentionable")).StatusCode);
    }

    [Fact]
    public async Task Mentionable_ListsActiveUsers()
    {
        await UserClientAsync("bia");
        var (_, project) = await NewTaskAsync(_admin);
        var list = await _admin.GetFromJsonAsync<List<MentionableUser>>($"/api/projects/{project}/mentionable", J);
        Assert.Contains(list!, u => u.Login == "bia" && u.Name == "BIA" && u.Kind == MentionTarget.User);
        Assert.Contains(list!, u => u.Login == "admin");
    }

    [Fact]
    public async Task Mentionable_IncludesGroupMembers_ByEmailHandle_OfThatProjectOnly()
    {
        await UserClientAsync("gil");
        var (_, project) = await NewTaskAsync(_admin);
        var (_, other) = await NewTaskAsync(_admin);
        var group = new NotificationGroupRequest("Sponsors", null, true, [NotificationCategory.Comments],
            [new RecipientDto("Maria Souza", "Maria.Souza@acme.com"), new RecipientDto(null, "pedro@acme.com"), new RecipientDto("Gil Falso", "gil@acme.com")]);
        Assert.True((await _admin.PostAsJsonAsync($"/api/projects/{project}/notifications/groups", group, J)).IsSuccessStatusCode);

        var list = (await _admin.GetFromJsonAsync<List<MentionableUser>>($"/api/projects/{project}/mentionable", J))!;
        Assert.Contains(list, u => u.Login == "maria.souza" && u.Name == "Maria Souza" && u.Kind == MentionTarget.Member);
        Assert.Contains(list, u => u.Login == "pedro" && u.Name == "pedro" && u.Kind == MentionTarget.Member);
        Assert.Equal(MentionTarget.User, list.Single(u => u.Login == "gil").Kind); // usuário do sistema tem prioridade sobre o signatário
        Assert.DoesNotContain(await _admin.GetFromJsonAsync<List<MentionableUser>>($"/api/projects/{other}/mentionable", J) ?? [], u => u.Login == "maria.souza");
    }

    [Fact]
    public async Task Comment_MentioningGroupMember_QueuesDirectEmail_ForThatPersonOnly()
    {
        var publisher = new CapturingPublisher();
        var host = factory.WithWebHostBuilder(b => b.ConfigureTestServices(s => s.Replace(ServiceDescriptor.Singleton<INotificationPublisher>(publisher))));
        var client = host.CreateClient();
        var login = await client.PostAsJsonAsync("/api/auth/login", new LoginRequest("admin", "admin123"));
        client.DefaultRequestHeaders.Authorization = new("Bearer", (await login.Content.ReadFromJsonAsync<LoginResponse>())!.Token);

        var (url, project) = await NewTaskAsync(client);
        await client.PostAsJsonAsync($"/api/projects/{project}/notifications/groups", new NotificationGroupRequest("G", null, true, [NotificationCategory.Project],
            [new RecipientDto("Maria Souza", "maria.souza@acme.com"), new RecipientDto("Outro", "outro@acme.com")]), J);

        await client.PostAsJsonAsync(url, new CommentRequest(CommentKind.Decision, "@maria.souza pode aprovar?", null), J);

        var direct = Assert.Single(publisher.Sent, n => n.IsDirect);
        var to = Assert.Single(direct.DirectTo!);
        Assert.Equal("maria.souza@acme.com", to.Email);
        Assert.Equal(project, direct.ProjectId);
        Assert.Contains("pode aprovar", direct.Lines[0]);
    }

    [Fact]
    public async Task Comment_NotifiesMentionedUser_AndReadFlowWorks()
    {
        var ana = await UserClientAsync("ana");
        var url = await CommentUrlAsync();

        await _admin.PostAsJsonAsync(url, new CommentRequest(CommentKind.Decision, "@ana aprova o prazo? cc @admin @fantasma", null), J);

        var inbox = await InboxAsync(ana);
        var item = Assert.Single(inbox.Items);
        Assert.Equal(1, inbox.Unread);
        Assert.Equal("admin", item.Actor);
        Assert.Equal("Tarefa", item.TaskName);
        Assert.Contains("aprova o prazo", item.Message);
        Assert.False(item.Read);
        Assert.Empty((await InboxAsync(_admin)).Items); // o autor não se avisa; login inexistente é ignorado

        var afterRead = await (await ana.PostAsync($"/api/me/notifications/{item.Id}/read", null)).Content.ReadFromJsonAsync<UserNotificationsResponse>(J);
        Assert.Equal(0, afterRead!.Unread);
        Assert.True(afterRead.Items[0].Read);
    }

    [Fact]
    public async Task Edit_NotifiesOnlyNewlyMentioned()
    {
        var carla = await UserClientAsync("carla");
        var davi = await UserClientAsync("davi");
        var url = await CommentUrlAsync();

        var list = await (await _admin.PostAsJsonAsync(url, new CommentRequest(CommentKind.Note, "Olá @carla", null), J)).Content.ReadFromJsonAsync<List<CommentResponse>>(J);
        var put = $"{url[..url.IndexOf("/schedule", StringComparison.Ordinal)]}/comments/{list![0].Id}";
        await _admin.PutAsJsonAsync(put, new CommentRequest(CommentKind.Note, "Olá @carla e @davi", null), J);

        Assert.Single((await InboxAsync(carla)).Items);
        Assert.Single((await InboxAsync(davi)).Items);
    }

    [Fact]
    public async Task ReadAll_ClearsUnread_AndOthersCannotReadMine()
    {
        var eva = await UserClientAsync("eva");
        var fabio = await UserClientAsync("fabio");
        var url = await CommentUrlAsync();
        await _admin.PostAsJsonAsync(url, new CommentRequest(CommentKind.Note, "@eva um", null), J);
        await _admin.PostAsJsonAsync(url, new CommentRequest(CommentKind.Note, "@eva dois", null), J);

        var inbox = await InboxAsync(eva);
        Assert.Equal(2, inbox.Unread);
        Assert.Equal(HttpStatusCode.NotFound, (await fabio.PostAsync($"/api/me/notifications/{inbox.Items[0].Id}/read", null)).StatusCode);

        var done = await (await eva.PostAsync("/api/me/notifications/read-all", null)).Content.ReadFromJsonAsync<UserNotificationsResponse>(J);
        Assert.Equal(0, done!.Unread);
    }
}
