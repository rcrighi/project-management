using Kronyx.Application.Common;
using Kronyx.Application.Schedules;
using Kronyx.Domain.Calendars;
using Kronyx.Domain.Common;
using Kronyx.Domain.Projects;
using Kronyx.Domain.Resources;

namespace Kronyx.Application.Calendars;

public class CalendarService(ICalendarRepository repository, IResourceRepository resources, IProjectRepository projects, IScheduleService schedule) : ICalendarService
{
    public const string DefaultName = "Calendário padrão";

    public async Task<IReadOnlyList<CalendarResponse>> ListAsync(Guid projectId, CancellationToken ct = default)
    {
        await EnsureProjectAsync(projectId, ct);
        await EnsureDefaultBaseAsync(projectId, ct);
        var calendars = await repository.ListAsync(projectId, ct);
        var events = (await repository.ListEventsAsync(projectId, ct)).ToLookup(e => e.CalendarId);
        var names = (await resources.ListAsync(projectId, ct)).ToDictionary(r => r.Id, r => r.Name);
        var followers = calendars.Where(c => c.BaseCalendarId is not null).GroupBy(c => c.BaseCalendarId!.Value).ToDictionary(g => g.Key, g => g.Count());
        var baseDays = calendars.Where(c => c.Kind == CalendarKind.Base).ToDictionary(c => c.Id, c => c.WorkDayList);

        var list = new List<CalendarResponse>();
        foreach (var c in calendars)
        {
            var name = c.Name;
            var days = c.WorkDayList;
            if (c.Kind == CalendarKind.Individual)
            {
                if (c.ResourceId is null || !names.TryGetValue(c.ResourceId.Value, out var resourceName)) continue; // pessoa excluída
                name = resourceName;
                days = c.BaseCalendarId is { } b && baseDays.TryGetValue(b, out var d) ? d : [1, 2, 3, 4, 5];
            }
            list.Add(new CalendarResponse(c.Id, name, c.Kind, days, c.IsDefault, c.BaseCalendarId, c.ResourceId,
                followers.GetValueOrDefault(c.Id), events[c.Id].Select(CalendarEventResponse.From).ToList()));
        }
        return list;
    }

    public async Task<CalendarResponse> CreateBaseAsync(Guid projectId, CalendarRequest request, CancellationToken ct = default)
    {
        await EnsureProjectAsync(projectId, ct);
        await EnsureDefaultBaseAsync(projectId, ct);
        var calendar = ProjectCalendar.CreateBase(projectId, request.Name, request.WorkDays, false);
        await EnsureNameFreeAsync(projectId, calendar.Name, null, ct);
        await repository.AddAsync(calendar, ct);
        if (request.IsDefault) await MakeDefaultAsync(projectId, calendar, ct);
        await repository.SaveChangesAsync(ct);
        return await ViewAsync(projectId, calendar.Id, ct);
    }

    public async Task<CalendarResponse> UpdateBaseAsync(Guid projectId, Guid id, CalendarRequest request, CancellationToken ct = default)
    {
        var calendar = await FindAsync(projectId, id, ct);
        if (calendar.Kind != CalendarKind.Base) throw new DomainException("Somente o calendário base pode ser editado aqui.");
        calendar.Update(request.Name, request.WorkDays);
        await EnsureNameFreeAsync(projectId, calendar.Name, id, ct);
        if (request.IsDefault && !calendar.IsDefault) await MakeDefaultAsync(projectId, calendar, ct);
        await SaveAndRescheduleAsync(projectId, ct);
        return await ViewAsync(projectId, id, ct);
    }

    public async Task DeleteAsync(Guid projectId, Guid id, CancellationToken ct = default)
    {
        var calendar = await FindAsync(projectId, id, ct);
        if (calendar.Kind == CalendarKind.Base)
        {
            if (calendar.IsDefault) throw new ConflictException("Defina outro calendário como padrão antes de excluir este.");
            var followers = await repository.CountFollowersAsync(id, ct);
            if (followers > 0) throw new ConflictException($"{followers} pessoa(s) seguem este calendário. Troque o calendário base delas antes de excluir.");
        }
        await repository.RemoveEventsOfAsync(id, ct);
        repository.Remove(calendar);
        await SaveAndRescheduleAsync(projectId, ct);
    }

    public async Task<CalendarResponse> SetResourceCalendarAsync(Guid projectId, Guid resourceId, ResourceCalendarRequest request, CancellationToken ct = default)
    {
        await EnsureProjectAsync(projectId, ct);
        _ = await resources.GetByIdAsync(projectId, resourceId, ct) ?? throw new NotFoundException("Recurso não encontrado.");
        var defaultBase = await EnsureDefaultBaseAsync(projectId, ct);
        var baseId = request.BaseCalendarId ?? defaultBase.Id;
        var target = await repository.GetByIdAsync(projectId, baseId, ct);
        if (target is not { Kind: CalendarKind.Base }) throw new NotFoundException("Calendário base não encontrado.");

        var calendar = await repository.GetByResourceAsync(projectId, resourceId, ct);
        if (calendar is null)
        {
            calendar = ProjectCalendar.CreateIndividual(projectId, resourceId, baseId);
            await repository.AddAsync(calendar, ct);
        }
        else calendar.Follow(baseId);
        await SaveAndRescheduleAsync(projectId, ct);
        return await ViewAsync(projectId, calendar.Id, ct);
    }

    public async Task<CalendarResponse> AddEventAsync(Guid projectId, Guid calendarId, CalendarEventRequest request, CancellationToken ct = default)
    {
        var calendar = await FindAsync(projectId, calendarId, ct);
        EnsureTypeAllowed(calendar, request.Type);
        var ev = CalendarEvent.Create(calendarId, request.Type, request.Title, request.Start, request.End);
        await repository.AddEventAsync(ev, ct);
        await SaveAndRescheduleAsync(projectId, ct);
        return await ViewAsync(projectId, calendarId, ct);
    }

    public async Task<CalendarResponse> UpdateEventAsync(Guid projectId, Guid calendarId, Guid eventId, CalendarEventRequest request, CancellationToken ct = default)
    {
        var calendar = await FindAsync(projectId, calendarId, ct);
        EnsureTypeAllowed(calendar, request.Type);
        var ev = await repository.GetEventAsync(calendarId, eventId, ct) ?? throw new NotFoundException("Evento não encontrado.");
        ev.Update(request.Type, request.Title, request.Start, request.End);
        await SaveAndRescheduleAsync(projectId, ct);
        return await ViewAsync(projectId, calendarId, ct);
    }

    public async Task<CalendarResponse> DeleteEventAsync(Guid projectId, Guid calendarId, Guid eventId, CancellationToken ct = default)
    {
        await FindAsync(projectId, calendarId, ct);
        var ev = await repository.GetEventAsync(calendarId, eventId, ct) ?? throw new NotFoundException("Evento não encontrado.");
        repository.RemoveEvent(ev);
        await SaveAndRescheduleAsync(projectId, ct);
        return await ViewAsync(projectId, calendarId, ct);
    }

    /// <summary>Grava a mudança e reagenda o cronograma, já que as datas das tarefas dependem dos calendários.</summary>
    private async Task SaveAndRescheduleAsync(Guid projectId, CancellationToken ct)
    {
        await repository.SaveChangesAsync(ct);
        await schedule.RecalculateAsync(projectId, ct);
    }

    /// <summary>No calendário base só entram feriados (e recessos); ausências pertencem às pessoas.</summary>
    private static void EnsureTypeAllowed(ProjectCalendar calendar, CalendarEventType type)
    {
        if (calendar.Kind == CalendarKind.Base && type is not (CalendarEventType.Holiday or CalendarEventType.Other))
            throw new DomainException("No calendário base só é possível cadastrar feriados ou recessos; ausências ficam no calendário de cada pessoa.");
    }

    private async Task<CalendarResponse> ViewAsync(Guid projectId, Guid id, CancellationToken ct)
        => (await ListAsync(projectId, ct)).First(c => c.Id == id);

    private async Task<ProjectCalendar> EnsureDefaultBaseAsync(Guid projectId, CancellationToken ct)
    {
        var all = await repository.ListAsync(projectId, ct);
        var existing = all.FirstOrDefault(c => c.Kind == CalendarKind.Base && c.IsDefault) ?? all.FirstOrDefault(c => c.Kind == CalendarKind.Base);
        if (existing is not null) return await repository.GetByIdAsync(projectId, existing.Id, ct) ?? existing;
        var created = ProjectCalendar.CreateBase(projectId, DefaultName, [1, 2, 3, 4, 5], true);
        await repository.AddAsync(created, ct);
        await repository.SaveChangesAsync(ct);
        return created;
    }

    private async Task MakeDefaultAsync(Guid projectId, ProjectCalendar calendar, CancellationToken ct)
    {
        foreach (var other in await repository.ListAsync(projectId, ct))
            if (other.IsDefault && other.Id != calendar.Id && await repository.GetByIdAsync(projectId, other.Id, ct) is { } tracked) tracked.SetDefault(false);
        calendar.SetDefault(true);
    }

    private async Task EnsureNameFreeAsync(Guid projectId, string name, Guid? ownId, CancellationToken ct)
    {
        if (await repository.BaseNameExistsAsync(projectId, name, ownId, ct)) throw new ConflictException("Já existe um calendário base com este nome neste projeto.");
    }

    private async Task EnsureProjectAsync(Guid projectId, CancellationToken ct)
    {
        if (await projects.GetByIdAsync(projectId, ct) is null) throw new NotFoundException("Projeto não encontrado.");
    }

    private async Task<ProjectCalendar> FindAsync(Guid projectId, Guid id, CancellationToken ct)
        => await repository.GetByIdAsync(projectId, id, ct) ?? throw new NotFoundException("Calendário não encontrado.");
}
