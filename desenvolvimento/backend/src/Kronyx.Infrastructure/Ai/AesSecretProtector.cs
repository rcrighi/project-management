using System.Security.Cryptography;
using System.Text;
using Kronyx.Application.Ai;
using Microsoft.Extensions.Configuration;

namespace Kronyx.Infrastructure.Ai;

/// <summary>
/// AES-256-GCM com chave derivada de <c>Secrets:Key</c> (ou, na falta, de <c>Jwt:Key</c>).
/// Trocar essa chave torna as chaves de API já cadastradas ilegíveis: elas precisam ser informadas de novo.
/// </summary>
public class AesSecretProtector : ISecretProtector
{
    private readonly byte[] _key;

    public AesSecretProtector(IConfiguration config)
    {
        var material = config["Secrets:Key"] is { Length: > 0 } k ? k : config["Jwt:Key"];
        if (string.IsNullOrEmpty(material)) throw new InvalidOperationException("Configure Secrets:Key (ou Jwt:Key) para cifrar as chaves de IA.");
        _key = SHA256.HashData(Encoding.UTF8.GetBytes("kronyx.secrets.v1:" + material));
    }

    public string Protect(string plain)
    {
        var nonce = RandomNumberGenerator.GetBytes(12);
        var data = Encoding.UTF8.GetBytes(plain);
        var cipher = new byte[data.Length];
        var tag = new byte[16];
        using var aes = new AesGcm(_key, 16);
        aes.Encrypt(nonce, data, cipher, tag);
        return Convert.ToBase64String([.. nonce, .. tag, .. cipher]);
    }

    public string Unprotect(string protectedValue)
    {
        var raw = Convert.FromBase64String(protectedValue);
        if (raw.Length < 28) throw new CryptographicException("Valor cifrado inválido.");
        var plain = new byte[raw.Length - 28];
        using var aes = new AesGcm(_key, 16);
        aes.Decrypt(raw.AsSpan(0, 12), raw.AsSpan(28), raw.AsSpan(12, 16), plain);
        return Encoding.UTF8.GetString(plain);
    }
}
