using Kronyx.Domain.Audit;
using Kronyx.Domain.Projects;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Kronyx.Infrastructure.Persistence;

public class TaskAuditEntryConfiguration : IEntityTypeConfiguration<TaskAuditEntry>
{
    public void Configure(EntityTypeBuilder<TaskAuditEntry> builder)
    {
        builder.ToTable("task_audit");
        builder.HasKey(e => e.Id);
        builder.Property(e => e.TaskName).HasMaxLength(200).IsRequired();
        builder.Property(e => e.Action).HasConversion<string>().HasMaxLength(20);
        builder.Property(e => e.ChangedBy).HasMaxLength(100).IsRequired();
        builder.Property(e => e.Changes).IsRequired();
        builder.HasIndex(e => new { e.ProjectId, e.TaskId, e.At });
        builder.HasOne<Project>().WithMany().HasForeignKey(e => e.ProjectId).OnDelete(DeleteBehavior.Cascade);
    }
}
