using Kronyx.Domain.Mentions;
using Kronyx.Domain.Projects;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Kronyx.Infrastructure.Persistence;

public class UserNotificationConfiguration : IEntityTypeConfiguration<UserNotification>
{
    public void Configure(EntityTypeBuilder<UserNotification> builder)
    {
        builder.ToTable("user_notifications");
        builder.HasKey(n => n.Id);
        builder.Property(n => n.RecipientLogin).HasMaxLength(100).IsRequired();
        builder.Property(n => n.Actor).HasMaxLength(100).IsRequired();
        builder.Property(n => n.TaskName).HasMaxLength(200).IsRequired();
        builder.Property(n => n.Message).HasMaxLength(UserNotification.MaxMessageLength).IsRequired();
        builder.HasIndex(n => new { n.RecipientLogin, n.CreatedAt });
        builder.HasOne<Project>().WithMany().HasForeignKey(n => n.ProjectId).OnDelete(DeleteBehavior.Cascade);
    }
}
