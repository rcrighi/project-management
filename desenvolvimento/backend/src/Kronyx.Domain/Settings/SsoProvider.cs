using Kronyx.Domain.Common;

namespace Kronyx.Domain.Settings;

public record ActiveDirectoryData(string Server, int Port, bool UseSsl, string BaseDn, string Domain, string BindUser, string? BindPassword, string? LoginAttribute);
public record EntraIdData(string TenantId, string ClientId, string? ClientSecret, string? RedirectUrl);
public record FederationData(string ServiceEntityId, string ProviderEntityId, string ProviderLoginUrl, string? MetadataUrl, string Certificate);

public record SsoProviderData(
    string Name,
    SsoProviderType Type,
    bool Active,
    ActiveDirectoryData? ActiveDirectory,
    EntraIdData? EntraId,
    FederationData? Federation);

public class SsoProvider : Entity
{
    public string Name { get; private set; } = string.Empty;
    public SsoProviderType Type { get; private set; }
    public bool Active { get; private set; } = true;

    public string? AdServer { get; private set; }
    public int? AdPort { get; private set; }
    public bool AdUseSsl { get; private set; }
    public string? AdBaseDn { get; private set; }
    public string? AdDomain { get; private set; }
    public string? AdBindUser { get; private set; }
    public string? AdBindPassword { get; private set; }
    public string? AdLoginAttribute { get; private set; }

    public string? EntraTenantId { get; private set; }
    public string? EntraClientId { get; private set; }
    public string? EntraClientSecret { get; private set; }
    public string? EntraRedirectUrl { get; private set; }

    public string? FedServiceEntityId { get; private set; }
    public string? FedProviderEntityId { get; private set; }
    public string? FedProviderLoginUrl { get; private set; }
    public string? FedMetadataUrl { get; private set; }
    public string? FedCertificate { get; private set; }

    private SsoProvider() { }

    public static SsoProvider Create(SsoProviderData data)
    {
        var provider = new SsoProvider();
        provider.Apply(data, isNew: true);
        return provider;
    }

    /// <summary>Segredos em branco numa atualização mantêm o valor atual.</summary>
    public void Update(SsoProviderData data) => Apply(data, isNew: false);

    private void Apply(SsoProviderData data, bool isNew)
    {
        if (string.IsNullOrWhiteSpace(data.Name))
            throw new DomainException("O nome do provedor é obrigatório.");

        switch (data.Type)
        {
            case SsoProviderType.ActiveDirectory:
                var ad = data.ActiveDirectory ?? throw new DomainException("Dados do Active Directory são obrigatórios.");
                Require(ad.Server, "servidor"); Require(ad.BaseDn, "Base DN"); Require(ad.Domain, "domínio"); Require(ad.BindUser, "usuário de bind");
                if (ad.Port is < 1 or > 65535) throw new DomainException("Porta inválida.");
                var bindPassword = Secret(ad.BindPassword, AdBindPassword, isNew, "senha de bind");
                ClearProviderFields();
                AdServer = ad.Server.Trim(); AdPort = ad.Port; AdUseSsl = ad.UseSsl; AdBaseDn = ad.BaseDn.Trim();
                AdDomain = ad.Domain.Trim(); AdBindUser = ad.BindUser.Trim(); AdBindPassword = bindPassword;
                AdLoginAttribute = string.IsNullOrWhiteSpace(ad.LoginAttribute) ? "sAMAccountName" : ad.LoginAttribute.Trim();
                break;

            case SsoProviderType.MicrosoftEntraId:
                var entra = data.EntraId ?? throw new DomainException("Dados do Microsoft EntraID são obrigatórios.");
                Require(entra.TenantId, "Tenant ID"); Require(entra.ClientId, "Client ID");
                var secret = Secret(entra.ClientSecret, EntraClientSecret, isNew, "Client Secret");
                ClearProviderFields();
                EntraTenantId = entra.TenantId.Trim(); EntraClientId = entra.ClientId.Trim(); EntraClientSecret = secret;
                EntraRedirectUrl = string.IsNullOrWhiteSpace(entra.RedirectUrl) ? null : entra.RedirectUrl.Trim();
                break;

            case SsoProviderType.Federation:
                var fed = data.Federation ?? throw new DomainException("Dados da federação são obrigatórios.");
                Require(fed.ServiceEntityId, "Entity ID do serviço"); Require(fed.ProviderEntityId, "Entity ID do provedor");
                Require(fed.ProviderLoginUrl, "URL de login do provedor"); Require(fed.Certificate, "certificado");
                ClearProviderFields();
                FedServiceEntityId = fed.ServiceEntityId.Trim(); FedProviderEntityId = fed.ProviderEntityId.Trim();
                FedProviderLoginUrl = fed.ProviderLoginUrl.Trim(); FedCertificate = fed.Certificate.Trim();
                FedMetadataUrl = string.IsNullOrWhiteSpace(fed.MetadataUrl) ? null : fed.MetadataUrl.Trim();
                break;

            default:
                throw new DomainException("Tipo de provedor inválido.");
        }

        Name = data.Name.Trim();
        Type = data.Type;
        Active = data.Active;
    }

    private static void Require(string? value, string field)
    {
        if (string.IsNullOrWhiteSpace(value))
            throw new DomainException($"Informe o campo {field}.");
    }

    private static string Secret(string? incoming, string? current, bool isNew, string field)
    {
        if (!string.IsNullOrWhiteSpace(incoming)) return incoming;
        if (!isNew && !string.IsNullOrWhiteSpace(current)) return current;
        throw new DomainException($"Informe o campo {field}.");
    }

    private void ClearProviderFields()
    {
        AdServer = AdBaseDn = AdDomain = AdBindUser = AdBindPassword = AdLoginAttribute = null;
        AdPort = null; AdUseSsl = false;
        EntraTenantId = EntraClientId = EntraClientSecret = EntraRedirectUrl = null;
        FedServiceEntityId = FedProviderEntityId = FedProviderLoginUrl = FedMetadataUrl = FedCertificate = null;
    }
}
