using Kronyx.Domain.Checklists;
using Kronyx.Domain.Projects;
using Kronyx.Domain.Schedules;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Kronyx.Infrastructure.Persistence;

public class ChecklistItemConfiguration : IEntityTypeConfiguration<ChecklistItem>
{
    public void Configure(EntityTypeBuilder<ChecklistItem> builder)
    {
        builder.ToTable("task_checklist_items");
        builder.HasKey(i => i.Id);
        builder.Property(i => i.Title).HasMaxLength(ChecklistItem.MaxTitleLength).IsRequired();
        builder.Property(i => i.Status).HasConversion<string>().HasMaxLength(10);
        builder.Property(i => i.CreatedBy).HasMaxLength(100).IsRequired();
        builder.HasIndex(i => new { i.ProjectId, i.TaskId });
        builder.HasOne<Project>().WithMany().HasForeignKey(i => i.ProjectId).OnDelete(DeleteBehavior.Cascade);
        builder.HasOne<ScheduleTask>().WithMany().HasForeignKey(i => i.TaskId).OnDelete(DeleteBehavior.Cascade);
    }
}
