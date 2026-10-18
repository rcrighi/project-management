using Kronyx.Domain.Common;

namespace Kronyx.Domain.Settings;

/// <summary>Configurações globais do sistema (registro único).</summary>
public class SystemSettings : Entity
{
    public const int MaxBackgroundImageLength = 7_500_000;
    private static readonly string[] ImagePrefixes = ["data:image/jpeg;base64,", "data:image/png;base64,", "data:image/webp;base64,"];

    public string AppName { get; private set; } = "Project Management";
    public string SupportEmail { get; private set; } = string.Empty;

    public LoginType LoginType { get; private set; } = LoginType.Single;
    public string? LoginBackgroundImage { get; private set; }

    public bool RequirePeriodicPasswordChange { get; private set; }
    public int PasswordValidityDays { get; private set; } = 90;
    public int MaxLoginAttempts { get; private set; } = 5;
    public int LockoutMinutes { get; private set; } = 15;
    public int SessionExpirationMinutes { get; private set; } = 30;

    // ---- notificações: conta SMTP usada para enviar e-mails ----
    public bool SmtpEnabled { get; private set; }
    public string SmtpHost { get; private set; } = string.Empty;
    public int SmtpPort { get; private set; } = 587;
    public SmtpSecurity SmtpSecurity { get; private set; } = SmtpSecurity.StartTls;
    public string SmtpUsername { get; private set; } = string.Empty;
    /// <summary>Senha cifrada; nunca é devolvida pela API.</summary>
    public string? SmtpPasswordEncrypted { get; private set; }
    public string SmtpFromName { get; private set; } = string.Empty;
    public string SmtpFromEmail { get; private set; } = string.Empty;

    public static SystemSettings CreateDefault() => new();

    /// <summary>Confere os dados da conta SMTP (usado ao salvar e ao testar o envio).</summary>
    public static void ValidateSmtp(bool enabled, string host, int port, SmtpSecurity security, string username, string fromName, string fromEmail)
    {
        if (host.Length > 255) throw new DomainException("O servidor SMTP deve ter no máximo 255 caracteres.");
        if (port is < 1 or > 65535) throw new DomainException("A porta deve estar entre 1 e 65535.");
        if (!Enum.IsDefined(security)) throw new DomainException("Segurança da conexão inválida.");
        if (username.Length > 200) throw new DomainException("O usuário deve ter no máximo 200 caracteres.");
        if (fromName.Length > 100) throw new DomainException("O nome do remetente deve ter no máximo 100 caracteres.");
        if (fromEmail.Length > 200) throw new DomainException("O e-mail do remetente deve ter no máximo 200 caracteres.");
        if (fromEmail.Length > 0 && !IsEmail(fromEmail)) throw new DomainException("E-mail do remetente inválido.");
        if (!enabled) return;
        if (host.Length == 0) throw new DomainException("Informe o servidor SMTP.");
        if (fromEmail.Length == 0) throw new DomainException("Informe o e-mail do remetente.");
    }

    public static bool IsEmail(string value)
    {
        var at = value.IndexOf('@');
        return at > 0 && at == value.LastIndexOf('@') && at < value.Length - 1 && !value.Contains(' ') && value[(at + 1)..].Contains('.');
    }

    public void UpdateSmtp(bool enabled, string? host, int port, SmtpSecurity security, string? username, string? fromName, string? fromEmail)
    {
        var h = (host ?? string.Empty).Trim();
        var user = (username ?? string.Empty).Trim();
        var name = (fromName ?? string.Empty).Trim();
        var email = (fromEmail ?? string.Empty).Trim().ToLowerInvariant();
        ValidateSmtp(enabled, h, port, security, user, name, email);

        SmtpEnabled = enabled;
        SmtpHost = h;
        SmtpPort = port;
        SmtpSecurity = security;
        SmtpUsername = user;
        SmtpFromName = name;
        SmtpFromEmail = email;
    }

    /// <summary>Define a senha já cifrada; nulo remove a senha guardada.</summary>
    public void SetSmtpPassword(string? encrypted) => SmtpPasswordEncrypted = encrypted;

    public void UpdateGeneral(string appName, string? supportEmail)
    {
        if (string.IsNullOrWhiteSpace(appName))
            throw new DomainException("O nome da aplicação é obrigatório.");
        var email = (supportEmail ?? string.Empty).Trim();
        if (email.Length > 0 && !email.Contains('@'))
            throw new DomainException("E-mail de suporte inválido.");

        AppName = appName.Trim();
        SupportEmail = email.ToLowerInvariant();
    }

    public void UpdateLogin(LoginType type, string? backgroundImage)
    {
        var image = string.IsNullOrWhiteSpace(backgroundImage) ? null : backgroundImage.Trim();
        if (image is not null)
        {
            if (image.Length > MaxBackgroundImageLength)
                throw new DomainException("Arquivo muito grande. O tamanho máximo é 5 MB.");
            var valid = ImagePrefixes.Any(p => image.StartsWith(p, StringComparison.OrdinalIgnoreCase))
                        || image.StartsWith("https://", StringComparison.OrdinalIgnoreCase)
                        || image.StartsWith("http://", StringComparison.OrdinalIgnoreCase)
                        || image.StartsWith('/');
            if (!valid)
                throw new DomainException("Formato inválido. Envie um arquivo JPG, PNG ou WEBP.");
        }

        LoginType = type;
        LoginBackgroundImage = image;
    }

    public void UpdateSecurity(bool requirePeriodicChange, int passwordValidityDays, int maxAttempts, int lockoutMinutes, int sessionMinutes)
    {
        if (passwordValidityDays is < 1 or > 365)
            throw new DomainException("Os dias de validade da senha devem estar entre 1 e 365.");
        if (maxAttempts is < 1 or > 20)
            throw new DomainException("O máximo de tentativas deve estar entre 1 e 20.");
        if (lockoutMinutes is < 1 or > 1440)
            throw new DomainException("Os minutos de bloqueio devem estar entre 1 e 1440.");
        if (sessionMinutes is < 5 or > 1440)
            throw new DomainException("O tempo de expiração da sessão deve estar entre 5 e 1440 minutos.");

        RequirePeriodicPasswordChange = requirePeriodicChange;
        PasswordValidityDays = passwordValidityDays;
        MaxLoginAttempts = maxAttempts;
        LockoutMinutes = lockoutMinutes;
        SessionExpirationMinutes = sessionMinutes;
    }
}
