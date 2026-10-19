import { DomainError } from '../shared/DomainError'
import { addDays, dayOfWeek, daysInMonth, diffDays, monthStart } from '../schedules/dates'
import type { Resource } from '../resources/Resource'
import type { ScheduleTask } from '../schedules/Schedule'
import { L, LF, localized } from '../shared/Localization'

export type CalendarKind = 'Base' | 'Individual'
export type CalendarEventType = 'Holiday' | 'Vacation' | 'Leave' | 'TimeOff' | 'Other'

export interface CalendarEvent { id: string; type: CalendarEventType; title: string; start: string; end: string }

/** Calendário base (semana útil + feriados do projeto) ou individual (ausências e feriados de uma pessoa, seguindo um base). */
export interface ProjectCalendar {
  id: string
  /** No individual é o nome da pessoa. */
  name: string
  kind: CalendarKind
  /** Dias úteis da semana: 0 = domingo ... 6 = sábado. No individual vem do calendário base seguido. */
  workDays: number[]
  isDefault: boolean
  baseCalendarId: string | null
  resourceId: string | null
  /** Quantas pessoas seguem este calendário base. */
  followers: number
  events: CalendarEvent[]
}

export interface BaseCalendarInput { name: string; workDays: number[]; isDefault: boolean }
export interface CalendarEventInput { type: CalendarEventType; title: string; start: string; end: string }

export const MAX_EVENT_SPAN_DAYS = 366
export const WEEKDAY_NAMES = localized(['Domingo', 'Segunda', 'Terça', 'Quarta', 'Quinta', 'Sexta', 'Sábado'])
export const WEEKDAY_SHORT = localized(['Dom', 'Seg', 'Ter', 'Qua', 'Qui', 'Sex', 'Sáb'])
export const DEFAULT_WORK_DAYS = [1, 2, 3, 4, 5]

export interface EventTypeInfo { type: CalendarEventType; label: string; hint: string; absence: boolean; forBase: boolean }
export const EVENT_TYPES: EventTypeInfo[] = localized([
  { type: 'Holiday', label: 'Feriado', hint: 'Dia não trabalhado por todos', absence: false, forBase: true },
  { type: 'Other', label: 'Recesso', hint: 'Recesso ou ponto facultativo', absence: false, forBase: true },
  { type: 'Vacation', label: 'Férias', hint: 'Período de férias da pessoa', absence: true, forBase: false },
  { type: 'Leave', label: 'Licença', hint: 'Atestado, licença ou afastamento', absence: true, forBase: false },
  { type: 'TimeOff', label: 'Folga', hint: 'Folga ou banco de horas', absence: true, forBase: false },
])
export const eventTypeInfo = (type: CalendarEventType): EventTypeInfo => EVENT_TYPES.find((t) => t.type === type) ?? EVENT_TYPES[1]
export const isAbsence = (type: CalendarEventType) => eventTypeInfo(type).absence

export function validateBaseCalendar(input: BaseCalendarInput): BaseCalendarInput {
  const name = (input.name ?? '').trim()
  if (!name) throw new DomainError(L('O nome do calendário é obrigatório.'))
  if (name.length > 100) throw new DomainError(L('O nome deve ter no máximo 100 caracteres.'))
  const workDays = [...new Set(input.workDays)].filter((d) => d >= 0 && d <= 6).sort()
  if (!workDays.length) throw new DomainError(L('Selecione ao menos um dia útil na semana.'))
  return { name, workDays, isDefault: input.isDefault }
}

export function validateCalendarEvent(input: CalendarEventInput): CalendarEventInput {
  const title = (input.title ?? '').trim()
  if (!title) throw new DomainError(L('O título é obrigatório.'))
  if (title.length > 100) throw new DomainError(L('O título deve ter no máximo 100 caracteres.'))
  if (!input.start || !input.end) throw new DomainError(L('Informe as datas inicial e final.'))
  if (input.end < input.start) throw new DomainError(L('A data final não pode ser anterior à inicial.'))
  if (diffDays(input.end, input.start) >= MAX_EVENT_SPAN_DAYS) throw new DomainError(LF('O período deve ter no máximo {MAX_EVENT_SPAN_DAYS} dias.', { MAX_EVENT_SPAN_DAYS }))
  return { type: input.type, title, start: input.start, end: input.end }
}

/** Calendário base seguido por um individual (o próprio, se já for base). */
export function baseOf(calendar: ProjectCalendar, all: ProjectCalendar[]): ProjectCalendar | null {
  if (calendar.kind === 'Base') return calendar
  return all.find((c) => c.id === calendar.baseCalendarId && c.kind === 'Base') ?? null
}

export const calendarOfResource = (resourceId: string, all: ProjectCalendar[]) => all.find((c) => c.resourceId === resourceId) ?? null

export type DayKind = 'work' | 'off' | 'holiday' | 'absence'
export interface DayEvent { event: CalendarEvent; inherited: boolean }
export interface DayInfo { date: string; kind: DayKind; events: DayEvent[] }

const covers = (e: CalendarEvent, iso: string) => e.start <= iso && iso <= e.end

/** Situação do dia para o calendário: ausência própria > feriado (base ou próprio) > fora da semana útil > dia útil. */
export function dayInfo(iso: string, calendar: ProjectCalendar, all: ProjectCalendar[]): DayInfo {
  const base = baseOf(calendar, all)
  const events: DayEvent[] = []
  if (base && base.id !== calendar.id) for (const e of base.events) if (covers(e, iso)) events.push({ event: e, inherited: true })
  for (const e of calendar.events) if (covers(e, iso)) events.push({ event: e, inherited: false })
  const workDays = base?.workDays ?? calendar.workDays
  let kind: DayKind = 'work'
  if (events.some((x) => isAbsence(x.event.type))) kind = 'absence'
  else if (events.length) kind = 'holiday'
  else if (!workDays.includes(dayOfWeek(iso))) kind = 'off'
  return { date: iso, kind, events }
}

export interface MonthCell extends DayInfo { inMonth: boolean }

/** Grade do mês (semanas de domingo a sábado), completando com os dias dos meses vizinhos. */
export function buildMonthGrid(monthIso: string, calendar: ProjectCalendar, all: ProjectCalendar[]): MonthCell[] {
  const first = monthStart(monthIso)
  const gridStart = addDays(first, -dayOfWeek(first))
  const lastOfMonth = addDays(first, daysInMonth(first) - 1)
  const weeks = Math.ceil((diffDays(lastOfMonth, gridStart) + 1) / 7)
  return Array.from({ length: weeks * 7 }, (_, i) => {
    const date = addDays(gridStart, i)
    return { ...dayInfo(date, calendar, all), inMonth: date.slice(0, 7) === first.slice(0, 7) }
  })
}

export interface MonthSummary { workdays: number; holidays: number; absences: number }

/** No mês: dias efetivamente trabalhados, feriados e dias de ausência que caem na semana útil. */
export function monthSummary(monthIso: string, calendar: ProjectCalendar, all: ProjectCalendar[]): MonthSummary {
  const base = baseOf(calendar, all)
  const workDays = base?.workDays ?? calendar.workDays
  const out: MonthSummary = { workdays: 0, holidays: 0, absences: 0 }
  const first = monthStart(monthIso)
  for (let i = 0; i < daysInMonth(first); i++) {
    const info = dayInfo(addDays(first, i), calendar, all)
    if (info.kind === 'work') out.workdays++
    else if (workDays.includes(dayOfWeek(info.date))) {
      if (info.kind === 'absence') out.absences++
      else if (info.kind === 'holiday') out.holidays++
    }
  }
  return out
}

/** Ausência em andamento (ou a próxima) da pessoa, para os cartões da lista. */
export function absenceStatus(calendar: ProjectCalendar, today: string): { current: CalendarEvent | null; next: CalendarEvent | null } {
  const absences = calendar.events.filter((e) => isAbsence(e.type)).sort((a, b) => a.start.localeCompare(b.start))
  return {
    current: absences.find((e) => covers(e, today)) ?? null,
    next: absences.find((e) => e.start > today) ?? null,
  }
}

export interface AvailabilityConflict {
  taskId: string
  taskName: string
  resourceId: string
  resourceName: string
  /** Dias úteis da tarefa em que a pessoa está indisponível (feriado ou ausência). */
  days: number
  first: string
  /** Motivo do primeiro dia indisponível (ex.: Férias). */
  reason: string
}

/** Tarefas cujo período tem dias úteis em que um recurso atribuído tem feriado ou ausência no seu calendário. */
export function findAvailabilityConflicts(tasks: ScheduleTask[], resources: Resource[], calendars: ProjectCalendar[]): AvailabilityConflict[] {
  const byName = new Map(resources.map((r) => [r.name.toLowerCase(), r]))
  const found: AvailabilityConflict[] = []
  for (const task of tasks) {
    if (task.isSummary || !task.resourceNames || task.finish < task.start) continue
    const seen = new Set<string>()
    for (const raw of task.resourceNames.split(/[,;]/)) {
      const resource = byName.get(raw.trim().toLowerCase())
      if (!resource || seen.has(resource.id)) continue
      seen.add(resource.id)
      const calendar = calendarOfResource(resource.id, calendars)
      if (!calendar) continue
      const workDays = baseOf(calendar, calendars)?.workDays ?? calendar.workDays
      let days = 0, first = '', reason = ''
      for (let d = task.start; d <= task.finish; d = addDays(d, 1)) {
        if (!workDays.includes(dayOfWeek(d))) continue
        const info = dayInfo(d, calendar, calendars)
        if (info.kind !== 'holiday' && info.kind !== 'absence') continue
        if (!days) { first = d; reason = info.events[0]?.event.title ?? '' }
        days++
      }
      if (days) found.push({ taskId: task.id, taskName: task.name, resourceId: resource.id, resourceName: resource.name, days, first, reason })
    }
  }
  return found.sort((a, b) => a.first.localeCompare(b.first) || a.resourceName.localeCompare(b.resourceName))
}

export interface DayRules {
  /** Dia não trabalhado pelo calendário padrão do projeto (fora da semana útil ou feriado). */
  isOff: (iso: string) => boolean
  isHoliday: (iso: string) => boolean
  /** Nome do calendário padrão; vazio quando o projeto ainda não tem calendários. */
  name: string
}

/** Regras de dias do calendário base padrão do projeto, usadas para sombrear o cronograma; sem calendário vale seg–sex. */
export function projectDayRules(all: ProjectCalendar[]): DayRules {
  const bases = all.filter((c) => c.kind === 'Base')
  const standard = bases.find((c) => c.isDefault) ?? bases[0]
  if (!standard) return { isOff: (iso) => [0, 6].includes(dayOfWeek(iso)), isHoliday: () => false, name: '' }
  const isHoliday = (iso: string) => standard.events.some((e) => covers(e, iso))
  return { isOff: (iso) => !standard.workDays.includes(dayOfWeek(iso)) || isHoliday(iso), isHoliday, name: standard.name }
}

/** Calendário aplicado à tarefa: o de cada recurso com calendário individual, senão o padrão do projeto. */
export function taskCalendarLabel(resourceNames: string, resources: Resource[], all: ProjectCalendar[]): string {
  const byName = new Map(resources.map((r) => [r.name.toLowerCase(), r]))
  const own = [...new Set((resourceNames ?? '').split(/[,;]/).map((n) => n.trim()).filter(Boolean))]
    .flatMap((n) => { const r = byName.get(n.toLowerCase()); return r && calendarOfResource(r.id, all) ? [r.name] : [] })
  if (own.length) return LF('Calendário individual: {own}', { own: own.join(', ') })
  const name = projectDayRules(all).name
  return name ? `Calendário: ${name}` : ''
}

export const initialsOf = (name: string) => name.trim().split(/\s+/).slice(0, 2).map((p) => p[0]?.toUpperCase() ?? '').join('')
