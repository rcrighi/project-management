using Kronyx.Application.Ai;
using Kronyx.Domain.Common;
using Kronyx.Domain.Settings;

namespace Kronyx.Application.Notifications;

public interface INotificationSettingsService
{
    Task<NotificationSettingsResponse> GetAsync(CancellationToken ct = default);
    Task<NotificationSettingsResponse> UpdateAsync(NotificationSettingsRequest request, CancellationToken ct = default);
    Task<TestEmailResponse> SendTestAsync(TestEmailRequest request, CancellationToken ct = default);
}

public class NotificationSettingsService(ISettingsRepository repository, ISecretProtector secrets, IEmailSender sender) : INotificationSettingsService
{
    public async Task<NotificationSettingsResponse> GetAsync(CancellationToken ct = default)
        => NotificationSettingsResponse.From(await repository.GetAsync(ct));

    public async Task<NotificationSettingsResponse> UpdateAsync(NotificationSettingsRequest r, CancellationToken ct = default)
    {
        var settings = await repository.GetAsync(ct);
        settings.UpdateSmtp(r.Enabled, r.Host, r.Port, r.Security, r.Username, r.FromName, r.FromEmail);
        if (r.ClearPassword) settings.SetSmtpPassword(null);
        else if (!string.IsNullOrEmpty(r.Password)) settings.SetSmtpPassword(secrets.Protect(r.Password));
        await repository.SaveChangesAsync(ct);
        return NotificationSettingsResponse.From(settings);
    }

    public async Task<TestEmailResponse> SendTestAsync(TestEmailRequest request, CancellationToken ct = default)
    {
        var r = request.Settings;
        var to = (request.To ?? string.Empty).Trim();
        if (!SystemSettings.IsEmail(to)) throw new DomainException("Informe um e-mail de destino válido para o teste.");

        var host = (r.Host ?? string.Empty).Trim();
        var user = (r.Username ?? string.Empty).Trim();
        var fromName = (r.FromName ?? string.Empty).Trim();
        var fromEmail = (r.FromEmail ?? string.Empty).Trim();
        // O teste sempre exige servidor e remetente, mesmo com as notificações desativadas.
        SystemSettings.ValidateSmtp(true, host, r.Port, r.Security, user, fromName, fromEmail);

        var settings = await repository.GetAsync(ct);
        string? password = null;
        if (!r.ClearPassword)
            password = !string.IsNullOrEmpty(r.Password) ? r.Password
                : settings.SmtpPasswordEncrypted is { Length: > 0 } stored ? secrets.Unprotect(stored) : null;

        var app = settings.AppName;
        var message = new EmailMessage(to, $"Teste de notificação — {app}",
            $"Este é um e-mail de teste enviado pelo {app}.\nSe você recebeu esta mensagem, a conta SMTP está configurada corretamente.",
            $"<div style=\"font-family:Arial,sans-serif;max-width:480px\"><h2 style=\"color:#6e3f75\">{System.Net.WebUtility.HtmlEncode(app)}</h2>" +
            "<p>Este é um <b>e-mail de teste</b> das notificações.</p><p>Se você recebeu esta mensagem, a conta SMTP está configurada corretamente. ✅</p></div>");

        try
        {
            await sender.SendAsync(new SmtpAccount(host, r.Port, r.Security, user, password, fromName, fromEmail.ToLowerInvariant()), message, ct);
            return new TestEmailResponse(true, $"E-mail de teste enviado para {to}.");
        }
        catch (EmailSendException e)
        {
            return new TestEmailResponse(false, e.Message);
        }
    }
}
