using Kronyx.Domain.Settings;

namespace Kronyx.Application.Notifications;

public record SmtpAccount(string Host, int Port, SmtpSecurity Security, string Username, string? Password, string FromName, string FromEmail);

public record EmailMessage(string To, string Subject, string TextBody, string HtmlBody);

/// <summary>Falha ao enviar o e-mail, com mensagem clara para o usuário (sem dados sensíveis).</summary>
public class EmailSendException(string message, Exception? inner = null) : Exception(message, inner);

public interface IEmailSender
{
    /// <exception cref="EmailSendException">Conexão, autenticação ou entrega recusadas pelo servidor.</exception>
    Task SendAsync(SmtpAccount account, EmailMessage message, CancellationToken ct = default);
}
