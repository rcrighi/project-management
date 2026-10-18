using System.Net.Sockets;
using Kronyx.Application.Notifications;
using Kronyx.Domain.Settings;
using MailKit;
using MailKit.Net.Smtp;
using MailKit.Security;
using MimeKit;

namespace Kronyx.Infrastructure.Notifications;

/// <summary>Envio por SMTP (MailKit). As falhas viram mensagens claras, sem expor a senha.</summary>
public class SmtpEmailSender : IEmailSender
{
    private const int TimeoutMs = 15_000;

    public async Task SendAsync(SmtpAccount account, EmailMessage message, CancellationToken ct = default)
    {
        var mime = new MimeMessage();
        mime.From.Add(new MailboxAddress(account.FromName, account.FromEmail));
        mime.To.Add(MailboxAddress.Parse(message.To));
        mime.Subject = message.Subject;
        mime.Body = new BodyBuilder { TextBody = message.TextBody, HtmlBody = message.HtmlBody }.ToMessageBody();

        var options = account.Security switch
        {
            SmtpSecurity.Ssl => SecureSocketOptions.SslOnConnect,
            SmtpSecurity.StartTls => SecureSocketOptions.StartTls,
            _ => SecureSocketOptions.None,
        };

        using var client = new SmtpClient { Timeout = TimeoutMs };
        try
        {
            await client.ConnectAsync(account.Host, account.Port, options, ct);
            if (!string.IsNullOrEmpty(account.Username)) await client.AuthenticateAsync(account.Username, account.Password ?? string.Empty, ct);
            await client.SendAsync(mime, ct);
            await client.DisconnectAsync(true, ct);
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested) { throw; }
        catch (System.Security.Authentication.AuthenticationException e) { throw new EmailSendException("Falha na conexão segura (TLS/SSL). Confira o tipo de segurança e a porta do servidor.", e); }
        catch (SslHandshakeException e) { throw new EmailSendException("Falha na conexão segura (TLS/SSL). Confira o tipo de segurança e a porta do servidor.", e); }
        catch (MailKit.Security.AuthenticationException e) { throw new EmailSendException("O servidor recusou o usuário ou a senha. Confira as credenciais (alguns provedores exigem uma senha de aplicativo).", e); }
        catch (SmtpCommandException e) when (e.StatusCode is SmtpStatusCode.MailboxUnavailable or SmtpStatusCode.MailboxNameNotAllowed)
        { throw new EmailSendException($"O servidor recusou o destinatário ou o remetente ({(int)e.StatusCode}). Confira os e-mails informados.", e); }
        catch (SmtpCommandException e) { throw new EmailSendException($"O servidor SMTP recusou o envio ({(int)e.StatusCode}): {Clip(e.Message)}", e); }
        catch (SmtpProtocolException e) { throw new EmailSendException("O servidor não respondeu como um servidor SMTP. Confira o endereço, a porta e o tipo de segurança.", e); }
        catch (SocketException e) { throw new EmailSendException($"Não foi possível conectar a {account.Host}:{account.Port}. Confira o servidor, a porta e o firewall.", e); }
        catch (TimeoutException e) { throw new EmailSendException($"Tempo esgotado ao falar com {account.Host}:{account.Port}. Confira o servidor, a porta e o tipo de segurança.", e); }
        catch (IOException e) { throw new EmailSendException($"A conexão com {account.Host}:{account.Port} foi interrompida. Confira a porta e o tipo de segurança.", e); }
        catch (FormatException e) { throw new EmailSendException("Algum endereço de e-mail é inválido.", e); }
        catch (ServiceNotConnectedException e) { throw new EmailSendException("Não foi possível conectar ao servidor SMTP.", e); }
    }

    private static string Clip(string text) => text.Length > 160 ? text[..160] + "…" : text;
}
