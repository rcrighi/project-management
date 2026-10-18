using Kronyx.Domain.Notifications;

namespace Kronyx.Application.Notifications;

public record RecipientDto(string? Name, string? Email);

public record NotificationGroupRequest(string Name, string? Description, bool Active, IReadOnlyList<NotificationCategory> Categories, IReadOnlyList<RecipientDto> Members);

public record NotificationGroupResponse(
    Guid Id, string Name, string Description, bool Active, IReadOnlyList<NotificationCategory> Categories, IReadOnlyList<RecipientDto> Members, DateTime CreatedAt)
{
    public static NotificationGroupResponse From(NotificationGroup g)
        => new(g.Id, g.Name, g.Description, g.Active, g.Categories, g.Members.Select(m => new RecipientDto(m.Name, m.Email)).ToList(), g.CreatedAt);
}

/// <summary><c>EmailEnabled</c>: a conta SMTP do sistema está ativa e completa (sem ela nenhum e-mail sai).</summary>
public record NotificationGroupsResponse(IReadOnlyList<NotificationGroupResponse> Groups, bool EmailEnabled);

public record NotificationLogResponse(Guid Id, DateTime At, NotificationCategory Category, string Title, string Groups, int Recipients, int Sent, int Failed, string Error, bool IsTest)
{
    public static NotificationLogResponse From(NotificationLog l) => new(l.Id, l.At, l.Category, l.Title, l.Groups, l.Recipients, l.Sent, l.Failed, l.Error, l.IsTest);
}

public record GroupTestResponse(bool Sent, int Recipients, int Delivered, int Failed, string Message);
