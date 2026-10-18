using Kronyx.Domain.SourceControl;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Kronyx.Infrastructure.Persistence;

public class ScmConnectionConfiguration : IEntityTypeConfiguration<ScmConnection>
{
    public void Configure(EntityTypeBuilder<ScmConnection> builder)
    {
        builder.ToTable("scm_connections");
        builder.HasKey(c => c.Id);
        builder.Property(c => c.Name).HasMaxLength(ScmConnection.MaxNameLength).IsRequired();
        builder.Property(c => c.Provider).HasConversion<string>().HasMaxLength(30);
        builder.Property(c => c.BaseUrl).HasMaxLength(500);
        builder.Property(c => c.Username).HasMaxLength(100);
        builder.Property(c => c.Organization).HasMaxLength(100);
        builder.Property(c => c.EncryptedToken).HasMaxLength(2000);
        builder.Property(c => c.TokenHint).HasMaxLength(10);
    }
}
