import type { BaseCalendarInput, CalendarEventInput, ProjectCalendar } from './ProjectCalendar'

/** Os calendários pertencem a um projeto; os eventos devolvem o calendário já atualizado. */
export interface CalendarRepository {
  list(projectId: string): Promise<ProjectCalendar[]>
  createBase(projectId: string, input: BaseCalendarInput): Promise<ProjectCalendar>
  updateBase(projectId: string, id: string, input: BaseCalendarInput): Promise<ProjectCalendar>
  remove(projectId: string, id: string): Promise<void>
  /** Cria (ou atualiza) o calendário individual da pessoa; `baseCalendarId` nulo = o padrão do projeto. */
  setResourceCalendar(projectId: string, resourceId: string, baseCalendarId: string | null): Promise<ProjectCalendar>
  addEvent(projectId: string, calendarId: string, input: CalendarEventInput): Promise<ProjectCalendar>
  updateEvent(projectId: string, calendarId: string, eventId: string, input: CalendarEventInput): Promise<ProjectCalendar>
  removeEvent(projectId: string, calendarId: string, eventId: string): Promise<ProjectCalendar>
}
