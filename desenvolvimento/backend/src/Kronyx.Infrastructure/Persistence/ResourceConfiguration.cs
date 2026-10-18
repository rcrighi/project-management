using Kronyx.Domain.Projects;
using Kronyx.Domain.Resources;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Kronyx.Infrastructure.Persistence;

public class ResourceConfiguration : IEntityTypeConfiguration<Resource>
{
    public void Configure(EntityTypeBuilder<Resource> builder)
    {
        builder.ToTable("resources");
        builder.HasKey(r => r.Id);
        builder.Property(r => r.Name).HasMaxLength(Resource.MaxNameLength).IsRequired();
        builder.Property(r => r.Role).HasMaxLength(Resource.MaxRoleLength).IsRequired();
        builder.Property(r => r.HourlyRate).HasPrecision(12, 2);
        builder.HasIndex(r => r.ProjectId);
        builder.HasOne<Project>().WithMany().HasForeignKey(r => r.ProjectId).OnDelete(DeleteBehavior.Cascade);
    }
}
