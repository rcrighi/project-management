using Kronyx.Domain.Impacts;
using Kronyx.Domain.Projects;
using Kronyx.Domain.Schedules;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Kronyx.Infrastructure.Persistence;

public class TaskImpactConfiguration : IEntityTypeConfiguration<TaskImpact>
{
    public void Configure(EntityTypeBuilder<TaskImpact> builder)
    {
        builder.ToTable("task_impacts");
        builder.HasKey(i => i.Id);
        builder.Property(i => i.Category).HasConversion<string>().HasMaxLength(20);
        builder.Property(i => i.Reason).HasMaxLength(TaskImpact.MaxReasonLength);
        builder.Property(i => i.Severity).HasConversion<string>().HasMaxLength(10);
        builder.Property(i => i.Description).HasMaxLength(TaskImpact.MaxDescriptionLength).IsRequired();
        builder.Property(i => i.CreatedBy).HasMaxLength(100).IsRequired();
        builder.HasIndex(i => new { i.ProjectId, i.TaskId });
        builder.HasOne<Project>().WithMany().HasForeignKey(i => i.ProjectId).OnDelete(DeleteBehavior.Cascade);
        builder.HasOne<ScheduleTask>().WithMany().HasForeignKey(i => i.TaskId).OnDelete(DeleteBehavior.Cascade);
    }
}

public class ImpactReasonConfiguration : IEntityTypeConfiguration<ImpactReason>
{
    public void Configure(EntityTypeBuilder<ImpactReason> builder)
    {
        builder.ToTable("impact_reasons");
        builder.HasKey(r => r.Id);
        builder.Property(r => r.Name).HasMaxLength(TaskImpact.MaxReasonLength).IsRequired();
        builder.HasIndex(r => new { r.ProjectId, r.Name }).IsUnique();
        builder.HasOne<Project>().WithMany().HasForeignKey(r => r.ProjectId).OnDelete(DeleteBehavior.Cascade);
    }
}
