using Kronyx.Domain.Settings;
using Kronyx.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Kronyx.Infrastructure.Settings;

public class SettingsRepository(AppDbContext db) : ISettingsRepository
{
    public async Task<SystemSettings> GetAsync(CancellationToken ct = default)
    {
        var settings = await db.SystemSettings.FirstOrDefaultAsync(ct);
        if (settings is not null) return settings;

        settings = SystemSettings.CreateDefault();
        db.SystemSettings.Add(settings);
        await db.SaveChangesAsync(ct);
        return settings;
    }

    public async Task<IReadOnlyList<SsoProvider>> ListProvidersAsync(CancellationToken ct = default)
        => await db.SsoProviders.OrderBy(p => p.Name).ToListAsync(ct);

    public Task<SsoProvider?> GetProviderAsync(Guid id, CancellationToken ct = default)
        => db.SsoProviders.FirstOrDefaultAsync(p => p.Id == id, ct);

    public async Task AddProviderAsync(SsoProvider provider, CancellationToken ct = default)
        => await db.SsoProviders.AddAsync(provider, ct);

    public void RemoveProvider(SsoProvider provider) => db.SsoProviders.Remove(provider);

    public Task SaveChangesAsync(CancellationToken ct = default) => db.SaveChangesAsync(ct);
}
