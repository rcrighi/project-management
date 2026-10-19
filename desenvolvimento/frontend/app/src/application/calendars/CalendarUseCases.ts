import type { CalendarRepository } from '@/domain/calendars/CalendarRepository'
import { validateBaseCalendar, validateCalendarEvent, type BaseCalendarInput, type CalendarEventInput, type ProjectCalendar } from '@/domain/calendars/ProjectCalendar'

export class ListCalendars {
  constructor(private readonly repository: CalendarRepository) {}
  execute(projectId: string): Promise<ProjectCalendar[]> {
    return this.repository.list(projectId)
  }
}

export class SaveBaseCalendar {
  constructor(private readonly repository: CalendarRepository) {}
  /** Cria quando `id` é nulo; caso contrário atualiza. */
  execute(projectId: string, id: string | null, input: BaseCalendarInput): Promise<ProjectCalendar> {
    const valid = validateBaseCalendar(input)
    return id ? this.repository.updateBase(projectId, id, valid) : this.repository.createBase(projectId, valid)
  }
}

export class DeleteCalendar {
  constructor(private readonly repository: CalendarRepository) {}
  execute(projectId: string, id: string): Promise<void> {
    return this.repository.remove(projectId, id)
  }
}

export class SetResourceCalendar {
  constructor(private readonly repository: CalendarRepository) {}
  execute(projectId: string, resourceId: string, baseCalendarId: string | null): Promise<ProjectCalendar> {
    return this.repository.setResourceCalendar(projectId, resourceId, baseCalendarId)
  }
}

export class SaveCalendarEvent {
  constructor(private readonly repository: CalendarRepository) {}
  execute(projectId: string, calendarId: string, eventId: string | null, input: CalendarEventInput): Promise<ProjectCalendar> {
    const valid = validateCalendarEvent(input)
    return eventId ? this.repository.updateEvent(projectId, calendarId, eventId, valid) : this.repository.addEvent(projectId, calendarId, valid)
  }
}

export class DeleteCalendarEvent {
  constructor(private readonly repository: CalendarRepository) {}
  execute(projectId: string, calendarId: string, eventId: string): Promise<ProjectCalendar> {
    return this.repository.removeEvent(projectId, calendarId, eventId)
  }
}
