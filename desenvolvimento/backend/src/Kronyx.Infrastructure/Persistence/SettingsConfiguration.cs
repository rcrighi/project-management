using Kronyx.Domain.Settings;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Kronyx.Infrastructure.Persistence;

public class SystemSettingsConfiguration : IEntityTypeConfiguration<SystemSettings>
{
    public void Configure(EntityTypeBuilder<SystemSettings> builder)
    {
        builder.ToTable("system_settings");
        builder.HasKey(s => s.Id);
        builder.Property(s => s.AppName).HasMaxLength(200).IsRequired();
        builder.Property(s => s.SupportEmail).HasMaxLength(200).IsRequired();
        builder.Property(s => s.LoginType).HasConversion<string>().HasMaxLength(20);
        builder.Property(s => s.LoginBackgroundImage);
        builder.Property(s => s.SmtpHost).HasMaxLength(255).IsRequired();
        builder.Property(s => s.SmtpSecurity).HasConversion<string>().HasMaxLength(10);
        builder.Property(s => s.SmtpUsername).HasMaxLength(200).IsRequired();
        builder.Property(s => s.SmtpPasswordEncrypted).HasMaxLength(1000);
        builder.Property(s => s.SmtpFromName).HasMaxLength(100).IsRequired();
        builder.Property(s => s.SmtpFromEmail).HasMaxLength(200).IsRequired();
    }
}

public class SsoProviderConfiguration : IEntityTypeConfiguration<SsoProvider>
{
    public void Configure(EntityTypeBuilder<SsoProvider> builder)
    {
        builder.ToTable("sso_providers");
        builder.HasKey(p => p.Id);
        builder.Property(p => p.Name).HasMaxLength(200).IsRequired();
        builder.Property(p => p.Type).HasConversion<string>().HasMaxLength(30);
        builder.HasIndex(p => p.Name).IsUnique();
        foreach (var column in new[] { nameof(SsoProvider.AdServer), nameof(SsoProvider.AdBaseDn), nameof(SsoProvider.AdDomain), nameof(SsoProvider.AdBindUser), nameof(SsoProvider.AdBindPassword), nameof(SsoProvider.AdLoginAttribute),
                     nameof(SsoProvider.EntraTenantId), nameof(SsoProvider.EntraClientId), nameof(SsoProvider.EntraClientSecret), nameof(SsoProvider.EntraRedirectUrl),
                     nameof(SsoProvider.FedServiceEntityId), nameof(SsoProvider.FedProviderEntityId), nameof(SsoProvider.FedProviderLoginUrl), nameof(SsoProvider.FedMetadataUrl) })
            builder.Property(column).HasMaxLength(500);
    }
}
