using Kronyx.Application.Calendars;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Kronyx.Api.Controllers;

/// <summary>Calendários do projeto: bases (semana útil e feriados) e individuais (ausências e feriados por pessoa).</summary>
[ApiController]
[Authorize]
[Route("api/projects/{projectId:guid}")]
public class CalendarsController(ICalendarService service) : ControllerBase
{
    [HttpGet("calendars")]
    public async Task<ActionResult<IReadOnlyList<CalendarResponse>>> List(Guid projectId, CancellationToken ct)
        => Ok(await service.ListAsync(projectId, ct));

    [HttpPost("calendars")]
    public async Task<ActionResult<CalendarResponse>> Create(Guid projectId, CalendarRequest request, CancellationToken ct)
        => StatusCode(StatusCodes.Status201Created, await service.CreateBaseAsync(projectId, request, ct));

    [HttpPut("calendars/{id:guid}")]
    public async Task<ActionResult<CalendarResponse>> Update(Guid projectId, Guid id, CalendarRequest request, CancellationToken ct)
        => Ok(await service.UpdateBaseAsync(projectId, id, request, ct));

    [HttpDelete("calendars/{id:guid}")]
    public async Task<IActionResult> Delete(Guid projectId, Guid id, CancellationToken ct)
    {
        await service.DeleteAsync(projectId, id, ct);
        return NoContent();
    }

    [HttpPut("resources/{resourceId:guid}/calendar")]
    public async Task<ActionResult<CalendarResponse>> SetResourceCalendar(Guid projectId, Guid resourceId, ResourceCalendarRequest request, CancellationToken ct)
        => Ok(await service.SetResourceCalendarAsync(projectId, resourceId, request, ct));

    [HttpPost("calendars/{id:guid}/events")]
    public async Task<ActionResult<CalendarResponse>> AddEvent(Guid projectId, Guid id, CalendarEventRequest request, CancellationToken ct)
        => StatusCode(StatusCodes.Status201Created, await service.AddEventAsync(projectId, id, request, ct));

    [HttpPut("calendars/{id:guid}/events/{eventId:guid}")]
    public async Task<ActionResult<CalendarResponse>> UpdateEvent(Guid projectId, Guid id, Guid eventId, CalendarEventRequest request, CancellationToken ct)
        => Ok(await service.UpdateEventAsync(projectId, id, eventId, request, ct));

    [HttpDelete("calendars/{id:guid}/events/{eventId:guid}")]
    public async Task<ActionResult<CalendarResponse>> DeleteEvent(Guid projectId, Guid id, Guid eventId, CancellationToken ct)
        => Ok(await service.DeleteEventAsync(projectId, id, eventId, ct));
}
