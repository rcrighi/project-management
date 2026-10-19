import type { CalendarRepository } from '@/domain/calendars/CalendarRepository'
import type { BaseCalendarInput, CalendarEventInput, ProjectCalendar } from '@/domain/calendars/ProjectCalendar'
import type { HttpClient } from '../http/HttpClient'

export class HttpCalendarRepository implements CalendarRepository {
  constructor(private readonly http: HttpClient) {}

  private base = (projectId: string) => `/api/projects/${projectId}/calendars`

  list(projectId: string): Promise<ProjectCalendar[]> {
    return this.http.request('GET', this.base(projectId))
  }

  createBase(projectId: string, input: BaseCalendarInput): Promise<ProjectCalendar> {
    return this.http.request('POST', this.base(projectId), input)
  }

  updateBase(projectId: string, id: string, input: BaseCalendarInput): Promise<ProjectCalendar> {
    return this.http.request('PUT', `${this.base(projectId)}/${id}`, input)
  }

  async remove(projectId: string, id: string): Promise<void> {
    await this.http.request('DELETE', `${this.base(projectId)}/${id}`)
  }

  setResourceCalendar(projectId: string, resourceId: string, baseCalendarId: string | null): Promise<ProjectCalendar> {
    return this.http.request('PUT', `/api/projects/${projectId}/resources/${resourceId}/calendar`, { baseCalendarId })
  }

  addEvent(projectId: string, calendarId: string, input: CalendarEventInput): Promise<ProjectCalendar> {
    return this.http.request('POST', `${this.base(projectId)}/${calendarId}/events`, input)
  }

  updateEvent(projectId: string, calendarId: string, eventId: string, input: CalendarEventInput): Promise<ProjectCalendar> {
    return this.http.request('PUT', `${this.base(projectId)}/${calendarId}/events/${eventId}`, input)
  }

  removeEvent(projectId: string, calendarId: string, eventId: string): Promise<ProjectCalendar> {
    return this.http.request('DELETE', `${this.base(projectId)}/${calendarId}/events/${eventId}`)
  }
}
