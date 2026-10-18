using Kronyx.Domain.Boards;
using Kronyx.Domain.Projects;
using Kronyx.Domain.Schedules;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Kronyx.Infrastructure.Persistence;

public class ScheduleTaskConfiguration : IEntityTypeConfiguration<ScheduleTask>
{
    public void Configure(EntityTypeBuilder<ScheduleTask> builder)
    {
        builder.ToTable("schedule_tasks");
        builder.HasKey(t => t.Id);
        builder.Property(t => t.Name).HasMaxLength(200).IsRequired();
        builder.Property(t => t.ResourceNames).HasMaxLength(200).IsRequired();
        builder.Property(t => t.Notes).HasMaxLength(2000).IsRequired();
        builder.Property(t => t.Status).HasConversion<string>().HasMaxLength(20).HasDefaultValue(BoardStatus.New);
        builder.HasIndex(t => new { t.ProjectId, t.Position });
        builder.HasOne<Project>().WithMany().HasForeignKey(t => t.ProjectId).OnDelete(DeleteBehavior.Cascade);

        builder.OwnsMany(t => t.Dependencies, d =>
        {
            d.ToTable("schedule_task_dependencies");
            d.WithOwner().HasForeignKey("TaskId");
            d.Property<int>("Id");
            d.HasKey("Id");
            d.Property(x => x.Type).HasConversion<string>().HasMaxLength(2);
        });
        builder.Navigation(t => t.Dependencies).UsePropertyAccessMode(PropertyAccessMode.Field);
    }
}

public class BoardColumnConfiguration : IEntityTypeConfiguration<BoardColumn>
{
    public void Configure(EntityTypeBuilder<BoardColumn> builder)
    {
        builder.ToTable("board_columns");
        builder.HasKey(c => c.Id);
        builder.Property(c => c.Name).HasMaxLength(BoardColumn.MaxNameLength).IsRequired();
        builder.Property(c => c.Color).HasMaxLength(7).IsRequired();
        builder.Property(c => c.Category).HasConversion<string>().HasMaxLength(20);
        builder.HasIndex(c => new { c.ProjectId, c.Position });
        builder.HasOne<Project>().WithMany().HasForeignKey(c => c.ProjectId).OnDelete(DeleteBehavior.Cascade);
    }
}
