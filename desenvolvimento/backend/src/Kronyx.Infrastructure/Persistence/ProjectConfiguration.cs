using Kronyx.Domain.Projects;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Kronyx.Infrastructure.Persistence;

public class ProjectConfiguration : IEntityTypeConfiguration<Project>
{
    public void Configure(EntityTypeBuilder<Project> builder)
    {
        builder.ToTable("projects");
        builder.HasKey(p => p.Id);
        builder.Property(p => p.Name).HasMaxLength(200).IsRequired();
        builder.Property(p => p.Type).HasConversion<string>().HasMaxLength(20);
        builder.Property(p => p.Status).HasConversion<string>().HasMaxLength(20);
        builder.Property(p => p.Version).HasMaxLength(50).IsRequired();
        builder.Property(p => p.PlannedValue).HasPrecision(14, 2);
        builder.Property(p => p.ReturnValue).HasPrecision(14, 2);
        builder.OwnsMany(p => p.Repositories, r =>
        {
            r.ToJson("Repositories");
            r.Property(x => x.Name).HasMaxLength(100);
            r.Property(x => x.Url).HasMaxLength(500);
            r.Property(x => x.Branch).HasMaxLength(100);
        });
        builder.HasIndex(p => p.GroupId);
        builder.HasOne<ProjectGroup>().WithMany().HasForeignKey(p => p.GroupId).OnDelete(DeleteBehavior.Restrict);
    }
}

public class ProjectGroupConfiguration : IEntityTypeConfiguration<ProjectGroup>
{
    public void Configure(EntityTypeBuilder<ProjectGroup> builder)
    {
        builder.ToTable("project_groups");
        builder.HasKey(g => g.Id);
        builder.Property(g => g.Name).HasMaxLength(100).IsRequired();
        builder.HasOne<ProjectGroup>().WithMany().HasForeignKey(g => g.ParentId).OnDelete(DeleteBehavior.Restrict);
    }
}
