using Kronyx.Domain.Calendars;
using Kronyx.Domain.Projects;
using Kronyx.Domain.Resources;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Kronyx.Infrastructure.Persistence;

public class CalendarConfiguration : IEntityTypeConfiguration<ProjectCalendar>
{
    public void Configure(EntityTypeBuilder<ProjectCalendar> builder)
    {
        builder.ToTable("project_calendars");
        builder.HasKey(c => c.Id);
        builder.Ignore(c => c.WorkDayList);
        builder.Property(c => c.Name).HasMaxLength(ProjectCalendar.MaxNameLength).IsRequired();
        builder.Property(c => c.Kind).HasConversion<string>().HasMaxLength(20);
        builder.HasIndex(c => c.ProjectId);
        builder.HasIndex(c => c.ResourceId).IsUnique();
        builder.HasOne<Project>().WithMany().HasForeignKey(c => c.ProjectId).OnDelete(DeleteBehavior.Cascade);
        builder.HasOne<Resource>().WithMany().HasForeignKey(c => c.ResourceId).OnDelete(DeleteBehavior.Cascade);
        builder.HasOne<ProjectCalendar>().WithMany().HasForeignKey(c => c.BaseCalendarId).OnDelete(DeleteBehavior.Restrict);
    }
}

public class CalendarEventConfiguration : IEntityTypeConfiguration<CalendarEvent>
{
    public void Configure(EntityTypeBuilder<CalendarEvent> builder)
    {
        builder.ToTable("calendar_events");
        builder.HasKey(e => e.Id);
        builder.Property(e => e.Title).HasMaxLength(CalendarEvent.MaxTitleLength).IsRequired();
        builder.Property(e => e.Type).HasConversion<string>().HasMaxLength(20);
        builder.HasIndex(e => e.CalendarId);
        builder.HasOne<ProjectCalendar>().WithMany().HasForeignKey(e => e.CalendarId).OnDelete(DeleteBehavior.Cascade);
    }
}
