using Kronyx.Domain.Comments;

namespace Kronyx.Application.Mentions;

public interface IMentionService
{
    /// <summary>Quem pode ser mencionado no projeto: usuários ativos do sistema e signatários dos grupos de notificação (pelo e-mail).</summary>
    Task<IReadOnlyList<MentionableUser>> ListMentionableAsync(Guid projectId, CancellationToken ct = default);

    /// <summary>
    /// Avisa quem foi mencionado em (usuário: sino; signatário de grupo: e-mail) <paramref name="comment"/>. Em edições, <paramref name="previousContent"/> evita avisar de novo quem já tinha sido mencionado.
    /// Os avisos do sino entram no contexto e saem junto com o <c>SaveChanges</c> de quem chamou; os e-mails vão para a fila de envio. O autor nunca é avisado de si mesmo.
    /// </summary>
    Task NotifyAsync(TaskComment comment, string taskName, string actor, string? previousContent, CancellationToken ct = default);

    Task<UserNotificationsResponse> ListMineAsync(string login, CancellationToken ct = default);
    Task<UserNotificationsResponse> MarkReadAsync(string login, Guid id, CancellationToken ct = default);
    Task<UserNotificationsResponse> MarkAllReadAsync(string login, CancellationToken ct = default);
}
