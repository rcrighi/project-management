using Kronyx.Domain.Settings;

namespace Kronyx.Application.Notifications;

/// <summary>Conta SMTP. <c>Password</c> vazio mantém a senha guardada; <c>ClearPassword</c> a remove.</summary>
public record NotificationSettingsRequest(
    bool Enabled, string? Host, int Port, SmtpSecurity Security, string? Username, string? Password, bool ClearPassword, string? FromName, string? FromEmail);

public record NotificationSettingsResponse(
    bool Enabled, string Host, int Port, SmtpSecurity Security, string Username, bool HasPassword, string FromName, string FromEmail)
{
    public static NotificationSettingsResponse From(SystemSettings s)
        => new(s.SmtpEnabled, s.SmtpHost, s.SmtpPort, s.SmtpSecurity, s.SmtpUsername, !string.IsNullOrEmpty(s.SmtpPasswordEncrypted), s.SmtpFromName, s.SmtpFromEmail);
}

/// <summary>Envia um e-mail de teste com os dados do formulário (sem precisar salvar antes).</summary>
public record TestEmailRequest(NotificationSettingsRequest Settings, string To);

public record TestEmailResponse(bool Sent, string Message);
