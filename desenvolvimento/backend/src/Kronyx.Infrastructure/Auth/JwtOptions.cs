namespace Kronyx.Infrastructure.Auth;

public class JwtOptions
{
    public const string Section = "Jwt";

    public string Issuer { get; set; } = "kronyx";
    public string Audience { get; set; } = "kronyx-studio";
    /// <summary>Chave de assinatura (mínimo 32 caracteres). Defina via configuração/variável de ambiente.</summary>
    public string Key { get; set; } = string.Empty;
}
