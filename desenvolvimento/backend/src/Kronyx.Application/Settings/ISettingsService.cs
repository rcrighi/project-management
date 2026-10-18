using Kronyx.Domain.Settings;

namespace Kronyx.Application.Settings;

public interface ISettingsService
{
    Task<SettingsResponse> GetAsync(CancellationToken ct = default);
    Task<PublicSettingsResponse> GetPublicAsync(CancellationToken ct = default);
    Task<GeneralSettingsResponse> UpdateGeneralAsync(GeneralSettingsRequest request, CancellationToken ct = default);
    Task<LoginSettingsResponse> UpdateLoginAsync(LoginSettingsRequest request, CancellationToken ct = default);
    Task<SecuritySettingsResponse> UpdateSecurityAsync(SecuritySettingsRequest request, CancellationToken ct = default);
    Task<SsoProviderResponse> CreateProviderAsync(SsoProviderData request, CancellationToken ct = default);
    Task<SsoProviderResponse> UpdateProviderAsync(Guid id, SsoProviderData request, CancellationToken ct = default);
    Task DeleteProviderAsync(Guid id, CancellationToken ct = default);
}
