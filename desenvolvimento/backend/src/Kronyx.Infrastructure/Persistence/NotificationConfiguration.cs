using Kronyx.Domain.Notifications;
using Kronyx.Domain.Projects;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Kronyx.Infrastructure.Persistence;

public class NotificationGroupConfiguration : IEntityTypeConfiguration<NotificationGroup>
{
    public void Configure(EntityTypeBuilder<NotificationGroup> builder)
    {
        builder.ToTable("notification_groups");
        builder.HasKey(g => g.Id);
        builder.Property(g => g.Name).HasMaxLength(NotificationGroup.MaxNameLength).IsRequired();
        builder.Property(g => g.Description).HasMaxLength(NotificationGroup.MaxDescriptionLength).IsRequired();
        builder.Ignore(g => g.Categories);
        builder.HasIndex(g => g.ProjectId);
        builder.HasOne<Project>().WithMany().HasForeignKey(g => g.ProjectId).OnDelete(DeleteBehavior.Cascade);

        builder.OwnsMany(g => g.Members, m =>
        {
            m.ToTable("notification_group_members");
            m.WithOwner().HasForeignKey("GroupId");
            m.Property<int>("Id");
            m.HasKey("Id");
            m.Property(x => x.Name).HasMaxLength(NotificationGroup.MaxRecipientName).IsRequired();
            m.Property(x => x.Email).HasMaxLength(NotificationGroup.MaxEmailLength).IsRequired();
        });
        builder.Navigation(g => g.Members).UsePropertyAccessMode(PropertyAccessMode.Field);
    }
}

public class NotificationLogConfiguration : IEntityTypeConfiguration<NotificationLog>
{
    public void Configure(EntityTypeBuilder<NotificationLog> builder)
    {
        builder.ToTable("notification_logs");
        builder.HasKey(l => l.Id);
        builder.Property(l => l.Category).HasConversion<string>().HasMaxLength(12);
        builder.Property(l => l.Title).HasMaxLength(200).IsRequired();
        builder.Property(l => l.Groups).HasMaxLength(300).IsRequired();
        builder.Property(l => l.Error).HasMaxLength(500).IsRequired();
        builder.HasIndex(l => new { l.ProjectId, l.At });
        builder.HasOne<Project>().WithMany().HasForeignKey(l => l.ProjectId).OnDelete(DeleteBehavior.Cascade);
    }
}
