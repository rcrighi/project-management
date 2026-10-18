namespace Kronyx.Domain.Settings;

public interface ISettingsRepository
{
    /// <summary>Retorna as configurações, criando o registro padrão se ainda não existir.</summary>
    Task<SystemSettings> GetAsync(CancellationToken ct = default);
    Task<IReadOnlyList<SsoProvider>> ListProvidersAsync(CancellationToken ct = default);
    Task<SsoProvider?> GetProviderAsync(Guid id, CancellationToken ct = default);
    Task AddProviderAsync(SsoProvider provider, CancellationToken ct = default);
    void RemoveProvider(SsoProvider provider);
    Task SaveChangesAsync(CancellationToken ct = default);
}
