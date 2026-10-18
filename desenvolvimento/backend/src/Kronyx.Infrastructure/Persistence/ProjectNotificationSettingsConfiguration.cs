using Kronyx.Domain.Notifications;
using Kronyx.Domain.Projects;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Kronyx.Infrastructure.Persistence;

public class ProjectNotificationSettingsConfiguration : IEntityTypeConfiguration<ProjectNotificationSettings>
{
    public void Configure(EntityTypeBuilder<ProjectNotificationSettings> builder)
    {
        builder.ToTable("project_notification_settings");
        builder.HasKey(s => s.Id);
        builder.HasIndex(s => s.ProjectId).IsUnique();
        builder.HasOne<Project>().WithMany().HasForeignKey(s => s.ProjectId).OnDelete(DeleteBehavior.Cascade);
    }
}
