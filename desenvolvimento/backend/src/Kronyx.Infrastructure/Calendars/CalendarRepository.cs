using Kronyx.Domain.Calendars;
using Kronyx.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Kronyx.Infrastructure.Calendars;

public class CalendarRepository(AppDbContext db) : ICalendarRepository
{
    public async Task<IReadOnlyList<ProjectCalendar>> ListAsync(Guid projectId, CancellationToken ct = default)
        => await db.ProjectCalendars.AsNoTracking().Where(c => c.ProjectId == projectId).OrderBy(c => c.CreatedAt).ToListAsync(ct);

    public Task<ProjectCalendar?> GetByIdAsync(Guid projectId, Guid id, CancellationToken ct = default)
        => db.ProjectCalendars.FirstOrDefaultAsync(c => c.ProjectId == projectId && c.Id == id, ct);

    public Task<ProjectCalendar?> GetByResourceAsync(Guid projectId, Guid resourceId, CancellationToken ct = default)
        => db.ProjectCalendars.FirstOrDefaultAsync(c => c.ProjectId == projectId && c.ResourceId == resourceId, ct);

    public Task<bool> BaseNameExistsAsync(Guid projectId, string name, Guid? exceptId, CancellationToken ct = default)
    {
        var lower = name.Trim().ToLower();
        return db.ProjectCalendars.AnyAsync(c => c.ProjectId == projectId && c.Kind == CalendarKind.Base && c.Id != exceptId && c.Name.ToLower() == lower, ct);
    }

    public Task<int> CountFollowersAsync(Guid baseCalendarId, CancellationToken ct = default)
        => db.ProjectCalendars.CountAsync(c => c.BaseCalendarId == baseCalendarId, ct);

    public async Task<IReadOnlyList<CalendarEvent>> ListEventsAsync(Guid projectId, CancellationToken ct = default)
    {
        var ids = db.ProjectCalendars.Where(c => c.ProjectId == projectId).Select(c => c.Id);
        return await db.CalendarEvents.AsNoTracking().Where(e => ids.Contains(e.CalendarId)).OrderBy(e => e.Start).ThenBy(e => e.Title).ToListAsync(ct);
    }

    public Task<CalendarEvent?> GetEventAsync(Guid calendarId, Guid eventId, CancellationToken ct = default)
        => db.CalendarEvents.FirstOrDefaultAsync(e => e.CalendarId == calendarId && e.Id == eventId, ct);

    public async Task AddAsync(ProjectCalendar calendar, CancellationToken ct = default) => await db.ProjectCalendars.AddAsync(calendar, ct);

    public async Task AddEventAsync(CalendarEvent calendarEvent, CancellationToken ct = default) => await db.CalendarEvents.AddAsync(calendarEvent, ct);

    public void Remove(ProjectCalendar calendar) => db.ProjectCalendars.Remove(calendar);

    public void RemoveEvent(CalendarEvent calendarEvent) => db.CalendarEvents.Remove(calendarEvent);

    public async Task RemoveEventsOfAsync(Guid calendarId, CancellationToken ct = default)
        => db.CalendarEvents.RemoveRange(await db.CalendarEvents.Where(e => e.CalendarId == calendarId).ToListAsync(ct));

    public Task SaveChangesAsync(CancellationToken ct = default) => db.SaveChangesAsync(ct);
}
