import { ref } from 'vue'
import type { BaseCalendarInput, CalendarEventInput, ProjectCalendar } from '@/domain/calendars/ProjectCalendar'
import type { Container } from '@/infrastructure/di/container'
import { translateLiteral as tl } from '../i18n'

type CalendarDeps = Pick<Container, 'listCalendars' | 'saveBaseCalendar' | 'deleteCalendar' | 'setResourceCalendar' | 'saveCalendarEvent' | 'deleteCalendarEvent'>

export function useCalendars(deps: CalendarDeps, projectId: string) {
  const calendars = ref<ProjectCalendar[]>([])
  const loading = ref(true)
  const saving = ref(false)
  const error = ref('')

  const message = (e: unknown, fallback: string) => (e instanceof Error ? e.message : fallback)

  async function load() {
    loading.value = true
    try {
      calendars.value = await deps.listCalendars.execute(projectId)
    } catch (e) {
      error.value = message(e, tl('Não foi possível carregar os calendários.'))
    } finally {
      loading.value = false
    }
  }

  /** Executa uma gravação; devolve o resultado ou `null` (com `error` preenchido) em caso de falha. */
  async function run<T>(fallback: string, action: () => Promise<T>, reload = false): Promise<T | null> {
    saving.value = true
    error.value = ''
    try {
      const result = await action()
      if (reload) calendars.value = await deps.listCalendars.execute(projectId)
      return result
    } catch (e) {
      error.value = message(e, fallback)
      return null
    } finally {
      saving.value = false
    }
  }

  /** Substitui (ou acrescenta) o calendário devolvido pela API na lista. */
  function upsert(calendar: ProjectCalendar) {
    const i = calendars.value.findIndex((c) => c.id === calendar.id)
    if (i >= 0) calendars.value.splice(i, 1, calendar)
    else calendars.value.push(calendar)
  }

  const saveBase = (id: string | null, input: BaseCalendarInput) =>
    run(tl('Não foi possível salvar o calendário.'), () => deps.saveBaseCalendar.execute(projectId, id, input), true)

  const remove = (id: string) =>
    run(tl('Não foi possível excluir o calendário.'), async () => { await deps.deleteCalendar.execute(projectId, id) }, true)

  /** Vincula a pessoa a um calendário base, criando o calendário individual dela se ainda não existe. */
  async function follow(resourceId: string, baseCalendarId: string | null) {
    const calendar = await run(tl('Não foi possível salvar o calendário da pessoa.'), () => deps.setResourceCalendar.execute(projectId, resourceId, baseCalendarId), true)
    return calendar
  }

  async function saveEvent(calendarId: string, eventId: string | null, input: CalendarEventInput) {
    const calendar = await run(tl('Não foi possível salvar o evento.'), () => deps.saveCalendarEvent.execute(projectId, calendarId, eventId, input))
    if (calendar) upsert(calendar)
    return calendar
  }

  async function removeEvent(calendarId: string, eventId: string) {
    const calendar = await run(tl('Não foi possível excluir o evento.'), () => deps.deleteCalendarEvent.execute(projectId, calendarId, eventId))
    if (calendar) upsert(calendar)
    return calendar
  }

  return { calendars, loading, saving, error, load, saveBase, remove, follow, saveEvent, removeEvent }
}
