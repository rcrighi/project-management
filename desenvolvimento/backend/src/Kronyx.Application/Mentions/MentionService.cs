using System.Text.RegularExpressions;
using Kronyx.Application.Common;
using Kronyx.Application.Notifications;
using Kronyx.Domain.Comments;
using Kronyx.Domain.Mentions;
using Kronyx.Domain.Notifications;
using Kronyx.Domain.Users;

namespace Kronyx.Application.Mentions;

public partial class MentionService(IUserRepository users, INotificationRepository groups, IUserNotificationRepository notifications, INotificationPublisher publisher, TimeProvider clock) : IMentionService
{
    private const int InboxSize = 50;

    [GeneratedRegex(@"^[\w.\-]+$", RegexOptions.CultureInvariant)]
    private static partial Regex Handle();

    public async Task<IReadOnlyList<MentionableUser>> ListMentionableAsync(Guid projectId, CancellationToken ct = default)
        => (await DirectoryAsync(projectId, ct)).Values.Select(t => t.Info).OrderBy(t => t.Name, StringComparer.CurrentCultureIgnoreCase).ToList();

    public async Task NotifyAsync(TaskComment comment, string taskName, string actor, string? previousContent, CancellationToken ct = default)
    {
        if (!comment.Content.Contains('@')) return;
        var directory = await DirectoryAsync(comment.ProjectId, ct);
        var known = directory.Keys.ToHashSet(StringComparer.OrdinalIgnoreCase);
        var already = MentionParser.Resolve(previousContent, known).ToHashSet();
        var author = actor.Trim().ToLowerInvariant();
        var targets = MentionParser.Resolve(comment.Content, known).Where(h => h != author && !already.Contains(h)).Select(h => directory[h]).ToList();
        if (targets.Count == 0) return;

        var now = clock.GetUtcNow().UtcDateTime;
        var message = NotificationEvents.Clip(comment.Content);
        var inbox = targets.Where(t => t.Info.Kind == MentionTarget.User)
            .Select(t => UserNotification.Mention(t.Info.Login, comment.ProjectId, comment.TaskId, comment.Id, actor, taskName, message, now)).ToList();
        if (inbox.Count > 0) await notifications.AddRangeAsync(inbox, ct);

        var emails = targets.Where(t => t.Email is not null).Select(t => new NotificationRecipient(t.Info.Name, t.Email!)).ToList();
        if (emails.Count > 0)
            publisher.Publish(new ProjectNotification(comment.ProjectId, NotificationCategory.Comments, $"Você foi mencionado(a): {taskName}", [$"Tarefa \"{taskName}\": {message}"], actor, emails));
    }

    /// <summary>Handle → destino. Usuário do sistema tem prioridade; entre signatários, vale o primeiro com aquele handle.</summary>
    private async Task<Dictionary<string, (MentionableUser Info, string? Email)>> DirectoryAsync(Guid projectId, CancellationToken ct)
    {
        var map = new Dictionary<string, (MentionableUser, string?)>(StringComparer.OrdinalIgnoreCase);
        foreach (var u in await users.ListActiveAsync(ct)) map[u.Login] = (MentionableUser.From(u), null);
        foreach (var m in (await groups.ListGroupsAsync(projectId, ct)).SelectMany(g => g.Members))
        {
            var handle = m.Email[..m.Email.IndexOf('@')].ToLowerInvariant();
            if (!Handle().IsMatch(handle) || map.ContainsKey(handle)) continue;
            map[handle] = (new MentionableUser(handle, m.Name.Length > 0 ? m.Name : handle, MentionTarget.Member), m.Email);
        }
        return map;
    }

    public async Task<UserNotificationsResponse> ListMineAsync(string login, CancellationToken ct = default)
        => new((await notifications.ListAsync(login, InboxSize, ct)).Select(UserNotificationResponse.From).ToList(), await notifications.CountUnreadAsync(login, ct));

    public async Task<UserNotificationsResponse> MarkReadAsync(string login, Guid id, CancellationToken ct = default)
    {
        var item = await notifications.GetAsync(login, id, ct) ?? throw new NotFoundException("Notificação não encontrada.");
        item.MarkRead(clock.GetUtcNow().UtcDateTime);
        await notifications.SaveChangesAsync(ct);
        return await ListMineAsync(login, ct);
    }

    public async Task<UserNotificationsResponse> MarkAllReadAsync(string login, CancellationToken ct = default)
    {
        var now = clock.GetUtcNow().UtcDateTime;
        foreach (var item in await notifications.ListUnreadAsync(login, ct)) item.MarkRead(now);
        await notifications.SaveChangesAsync(ct);
        return await ListMineAsync(login, ct);
    }
}
