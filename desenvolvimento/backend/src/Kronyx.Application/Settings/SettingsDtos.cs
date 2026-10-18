using Kronyx.Domain.Settings;

namespace Kronyx.Application.Settings;

public record GeneralSettingsRequest(string AppName, string? SupportEmail);
public record LoginSettingsRequest(LoginType LoginType, string? BackgroundImageUrl);
public record SecuritySettingsRequest(bool RequirePeriodicPasswordChange, int PasswordValidityDays, int MaxLoginAttempts, int LockoutMinutes, int SessionExpirationMinutes);

public record GeneralSettingsResponse(string AppName, string SupportEmail);
public record SecuritySettingsResponse(bool RequirePeriodicPasswordChange, int PasswordValidityDays, int MaxLoginAttempts, int LockoutMinutes, int SessionExpirationMinutes);

public record ActiveDirectoryInfo(string Server, int Port, bool UseSsl, string BaseDn, string Domain, string BindUser, string LoginAttribute);
public record EntraIdInfo(string TenantId, string ClientId, string? RedirectUrl);
public record FederationInfo(string ServiceEntityId, string ProviderEntityId, string ProviderLoginUrl, string? MetadataUrl, string Certificate);

/// <summary>Segredos (senha de bind, client secret) nunca são devolvidos.</summary>
public record SsoProviderResponse(
    Guid Id, string Name, SsoProviderType Type, bool Active,
    ActiveDirectoryInfo? ActiveDirectory, EntraIdInfo? EntraId, FederationInfo? Federation)
{
    public static SsoProviderResponse From(SsoProvider p) => new(
        p.Id, p.Name, p.Type, p.Active,
        p.Type == SsoProviderType.ActiveDirectory
            ? new ActiveDirectoryInfo(p.AdServer!, p.AdPort ?? 389, p.AdUseSsl, p.AdBaseDn!, p.AdDomain!, p.AdBindUser!, p.AdLoginAttribute ?? "sAMAccountName") : null,
        p.Type == SsoProviderType.MicrosoftEntraId ? new EntraIdInfo(p.EntraTenantId!, p.EntraClientId!, p.EntraRedirectUrl) : null,
        p.Type == SsoProviderType.Federation
            ? new FederationInfo(p.FedServiceEntityId!, p.FedProviderEntityId!, p.FedProviderLoginUrl!, p.FedMetadataUrl, p.FedCertificate!) : null);
}

public record LoginSettingsResponse(LoginType LoginType, string? BackgroundImageUrl, SecuritySettingsResponse Security, IReadOnlyList<SsoProviderResponse> SsoProviders);

public record SettingsResponse(GeneralSettingsResponse General, LoginSettingsResponse Login);

public record PublicSsoProvider(Guid Id, string Name, SsoProviderType Type);

/// <summary>Dados exibidos na tela de login, antes da autenticação.</summary>
public record PublicSettingsResponse(string AppName, LoginType LoginType, string? BackgroundImageUrl, IReadOnlyList<PublicSsoProvider> SsoProviders);
