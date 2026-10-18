using Kronyx.Domain.Mentions;
using Kronyx.Domain.Users;

namespace Kronyx.Application.Mentions;

/// <summary>Quem pode ser citado com @. <paramref name="Login"/> é o login do usuário ou, para signatário de grupo, a parte do e-mail antes do @.</summary>
public record MentionableUser(string Login, string Name, MentionTarget Kind = MentionTarget.User)
{
    public static MentionableUser From(User u) => new(u.Login, u.Name);
}

/// <summary>User: usuário do sistema (recebe aviso no sino). Member: signatário de grupo de notificação do projeto (recebe por e-mail).</summary>
public enum MentionTarget { User, Member }

public record UserNotificationResponse(Guid Id, Guid ProjectId, Guid TaskId, Guid CommentId, string Actor, string TaskName, string Message, DateTime CreatedAt, bool Read)
{
    public static UserNotificationResponse From(UserNotification n) => new(n.Id, n.ProjectId, n.TaskId, n.CommentId, n.Actor, n.TaskName, n.Message, n.CreatedAt, n.ReadAt is not null);
}

public record UserNotificationsResponse(IReadOnlyList<UserNotificationResponse> Items, int Unread);
