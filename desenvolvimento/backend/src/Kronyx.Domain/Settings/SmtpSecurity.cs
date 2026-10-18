namespace Kronyx.Domain.Settings;

/// <summary>Como a conexão com o servidor SMTP é protegida.</summary>
public enum SmtpSecurity
{
    /// <summary>Sem criptografia (porta 25; só em rede interna confiável).</summary>
    None,
    /// <summary>Conexão inicia em texto e é elevada com STARTTLS (porta 587).</summary>
    StartTls,
    /// <summary>TLS/SSL desde o início da conexão (porta 465).</summary>
    Ssl,
}
