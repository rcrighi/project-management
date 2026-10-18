using Kronyx.Domain.Expenses;
using Kronyx.Domain.Projects;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Kronyx.Infrastructure.Persistence;

public class ProjectExpenseConfiguration : IEntityTypeConfiguration<ProjectExpense>
{
    public void Configure(EntityTypeBuilder<ProjectExpense> builder)
    {
        builder.ToTable("project_expenses");
        builder.HasKey(e => e.Id);
        builder.Property(e => e.Name).HasMaxLength(ProjectExpense.MaxNameLength).IsRequired();
        builder.Property(e => e.Nature).HasConversion<string>().HasMaxLength(10);
        builder.Property(e => e.Behavior).HasConversion<string>().HasMaxLength(10);
        builder.Property(e => e.Recurrence).HasConversion<string>().HasMaxLength(12);
        builder.Ignore(e => e.MonthlyEquivalent);
        builder.Property(e => e.Status).HasConversion<string>().HasMaxLength(10);
        builder.Property(e => e.UnitValue).HasPrecision(14, 2);
        builder.Property(e => e.Quantity).HasPrecision(14, 4);
        builder.Property(e => e.Unit).HasMaxLength(ProjectExpense.MaxUnitLength).IsRequired();
        builder.Property(e => e.Notes).HasMaxLength(ProjectExpense.MaxNotesLength).IsRequired();
        builder.Ignore(e => e.Total);
        builder.HasIndex(e => new { e.ProjectId, e.Date });
        builder.HasOne<Project>().WithMany().HasForeignKey(e => e.ProjectId).OnDelete(DeleteBehavior.Cascade);
    }
}
