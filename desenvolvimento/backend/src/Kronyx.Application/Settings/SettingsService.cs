using Kronyx.Application.Common;
using Kronyx.Domain.Common;
using Kronyx.Domain.Settings;

namespace Kronyx.Application.Settings;

public class SettingsService(ISettingsRepository repository) : ISettingsService
{
    public async Task<SettingsResponse> GetAsync(CancellationToken ct = default)
    {
        var settings = await repository.GetAsync(ct);
        return new SettingsResponse(General(settings), await LoginAsync(settings, ct));
    }

    public async Task<PublicSettingsResponse> GetPublicAsync(CancellationToken ct = default)
    {
        var settings = await repository.GetAsync(ct);
        var providers = (await repository.ListProvidersAsync(ct))
            .Where(p => p.Active)
            .Select(p => new PublicSsoProvider(p.Id, p.Name, p.Type))
            .ToList();
        return new PublicSettingsResponse(settings.AppName, settings.LoginType, settings.LoginBackgroundImage, providers);
    }

    public async Task<GeneralSettingsResponse> UpdateGeneralAsync(GeneralSettingsRequest request, CancellationToken ct = default)
    {
        var settings = await repository.GetAsync(ct);
        settings.UpdateGeneral(request.AppName, request.SupportEmail);
        await repository.SaveChangesAsync(ct);
        return General(settings);
    }

    public async Task<LoginSettingsResponse> UpdateLoginAsync(LoginSettingsRequest request, CancellationToken ct = default)
    {
        if (request.LoginType == LoginType.Sso && !(await repository.ListProvidersAsync(ct)).Any(p => p.Active))
            throw new DomainException("Cadastre e ative ao menos um provedor de SSO antes de usar o tipo SSO.");

        var settings = await repository.GetAsync(ct);
        settings.UpdateLogin(request.LoginType, request.BackgroundImageUrl);
        await repository.SaveChangesAsync(ct);
        return await LoginAsync(settings, ct);
    }

    public async Task<SecuritySettingsResponse> UpdateSecurityAsync(SecuritySettingsRequest request, CancellationToken ct = default)
    {
        var settings = await repository.GetAsync(ct);
        settings.UpdateSecurity(request.RequirePeriodicPasswordChange, request.PasswordValidityDays,
            request.MaxLoginAttempts, request.LockoutMinutes, request.SessionExpirationMinutes);
        await repository.SaveChangesAsync(ct);
        return Security(settings);
    }

    public async Task<SsoProviderResponse> CreateProviderAsync(SsoProviderData request, CancellationToken ct = default)
    {
        await EnsureUniqueNameAsync(request.Name, null, ct);
        var provider = SsoProvider.Create(request);
        await repository.AddProviderAsync(provider, ct);
        await repository.SaveChangesAsync(ct);
        return SsoProviderResponse.From(provider);
    }

    public async Task<SsoProviderResponse> UpdateProviderAsync(Guid id, SsoProviderData request, CancellationToken ct = default)
    {
        var provider = await FindProviderAsync(id, ct);
        await EnsureUniqueNameAsync(request.Name, id, ct);
        provider.Update(request);
        await repository.SaveChangesAsync(ct);
        return SsoProviderResponse.From(provider);
    }

    public async Task DeleteProviderAsync(Guid id, CancellationToken ct = default)
    {
        repository.RemoveProvider(await FindProviderAsync(id, ct));
        await repository.SaveChangesAsync(ct);
    }

    private async Task<SsoProvider> FindProviderAsync(Guid id, CancellationToken ct)
        => await repository.GetProviderAsync(id, ct) ?? throw new NotFoundException("Provedor de SSO não encontrado.");

    private async Task EnsureUniqueNameAsync(string name, Guid? ignoreId, CancellationToken ct)
    {
        var exists = (await repository.ListProvidersAsync(ct))
            .Any(p => p.Id != ignoreId && string.Equals(p.Name, name?.Trim(), StringComparison.OrdinalIgnoreCase));
        if (exists) throw new ConflictException("Já existe um provedor de SSO com este nome.");
    }

    private async Task<LoginSettingsResponse> LoginAsync(SystemSettings s, CancellationToken ct)
        => new(s.LoginType, s.LoginBackgroundImage, Security(s),
            (await repository.ListProvidersAsync(ct)).Select(SsoProviderResponse.From).ToList());

    private static GeneralSettingsResponse General(SystemSettings s) => new(s.AppName, s.SupportEmail);

    private static SecuritySettingsResponse Security(SystemSettings s)
        => new(s.RequirePeriodicPasswordChange, s.PasswordValidityDays, s.MaxLoginAttempts, s.LockoutMinutes, s.SessionExpirationMinutes);
}
