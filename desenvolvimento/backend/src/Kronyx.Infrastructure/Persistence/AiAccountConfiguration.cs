using Kronyx.Domain.Ai;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Kronyx.Infrastructure.Persistence;

public class AiAccountConfiguration : IEntityTypeConfiguration<AiAccount>
{
    public void Configure(EntityTypeBuilder<AiAccount> builder)
    {
        builder.ToTable("ai_accounts");
        builder.HasKey(a => a.Id);
        builder.Property(a => a.Name).HasMaxLength(AiAccount.MaxNameLength).IsRequired();
        builder.Property(a => a.Provider).HasConversion<string>().HasMaxLength(30);
        builder.Property(a => a.AuthMode).HasConversion<string>().HasMaxLength(20).HasDefaultValue(AiAuthMode.ApiKey);
        builder.Property(a => a.Model).HasMaxLength(100);
        builder.Property(a => a.BaseUrl).HasMaxLength(500);
        builder.Property(a => a.EncryptedApiKey).HasMaxLength(2000);
        builder.Property(a => a.ApiKeyHint).HasMaxLength(10);
    }
}
