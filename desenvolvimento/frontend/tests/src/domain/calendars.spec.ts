import { describe, expect, it } from 'vitest'
import {
  absenceStatus, baseOf, buildMonthGrid, dayInfo, findAvailabilityConflicts, initialsOf, monthSummary, validateBaseCalendar, validateCalendarEvent,
  type CalendarEvent, type ProjectCalendar,
} from '@/domain/calendars/ProjectCalendar'
import type { Resource } from '@/domain/resources/Resource'
import type { ScheduleTask } from '@/domain/schedules/Schedule'
import { DomainError } from '@/domain/shared/DomainError'

const ev = (id: string, type: CalendarEvent['type'], start: string, end = start, title = id): CalendarEvent => ({ id, type, title, start, end })
const base = (over: Partial<ProjectCalendar> = {}): ProjectCalendar => ({ id: 'b1', name: 'Padrão', kind: 'Base', workDays: [1, 2, 3, 4, 5], isDefault: true, baseCalendarId: null, resourceId: null, followers: 1, events: [], ...over })
const person = (over: Partial<ProjectCalendar> = {}): ProjectCalendar => ({ id: 'c1', name: 'Ana', kind: 'Individual', workDays: [1, 2, 3, 4, 5], isDefault: false, baseCalendarId: 'b1', resourceId: 'r1', followers: 0, events: [], ...over })

describe('validação', () => {
  it('normaliza o calendário base', () => {
    expect(validateBaseCalendar({ name: ' SP ', workDays: [5, 1, 1, 3], isDefault: false })).toEqual({ name: 'SP', workDays: [1, 3, 5], isDefault: false })
  })
  it.each([
    [{ name: ' ', workDays: [1], isDefault: false }, 'O nome do calendário é obrigatório.'],
    [{ name: 'X', workDays: [], isDefault: false }, 'Selecione ao menos um dia útil na semana.'],
  ])('recusa %j', (input, msg) => {
    expect(() => validateBaseCalendar(input)).toThrow(DomainError)
    expect(() => validateBaseCalendar(input)).toThrow(msg)
  })
  it.each([
    [{ type: 'Vacation' as const, title: '', start: '2026-11-02', end: '2026-11-03' }, 'O título é obrigatório.'],
    [{ type: 'Vacation' as const, title: 'F', start: '', end: '2026-11-03' }, 'Informe as datas inicial e final.'],
    [{ type: 'Vacation' as const, title: 'F', start: '2026-11-05', end: '2026-11-03' }, 'A data final não pode ser anterior à inicial.'],
    [{ type: 'Vacation' as const, title: 'F', start: '2026-01-01', end: '2027-01-02' }, 'O período deve ter no máximo 366 dias.'],
  ])('recusa evento %j', (input, msg) => expect(() => validateCalendarEvent(input)).toThrow(msg))
  it('apara o título do evento', () => {
    expect(validateCalendarEvent({ type: 'Leave', title: ' Atestado ', start: '2026-11-02', end: '2026-11-02' }).title).toBe('Atestado')
  })
})

describe('situação do dia', () => {
  const b = base({ events: [ev('nat', 'Holiday', '2026-12-25', '2026-12-25', 'Natal')] })
  const ana = person({ events: [ev('fer', 'Vacation', '2026-12-07', '2026-12-11', 'Férias'), ev('aniv', 'Holiday', '2026-12-16', '2026-12-16', 'Aniversário')] })
  const all = [b, ana]

  it('segue a semana útil do base', () => {
    expect(dayInfo('2026-12-02', ana, all).kind).toBe('work')
    expect(dayInfo('2026-12-05', ana, all).kind).toBe('off') // sábado
    expect(dayInfo('2026-12-05', base({ workDays: [1, 2, 3, 4, 5, 6] }), [])).toMatchObject({ kind: 'work' })
  })
  it('herda feriados do base e mantém os próprios', () => {
    const natal = dayInfo('2026-12-25', ana, all)
    expect(natal.kind).toBe('holiday')
    expect(natal.events).toEqual([{ event: b.events[0], inherited: true }])
    expect(dayInfo('2026-12-16', ana, all).events[0].inherited).toBe(false)
  })
  it('ausência vence feriado', () => {
    const c = person({ events: [ev('fer', 'Vacation', '2026-12-24', '2026-12-28')] })
    expect(dayInfo('2026-12-25', c, [b, c]).kind).toBe('absence')
  })
  it('o calendário base não herda de si mesmo', () => {
    expect(dayInfo('2026-12-25', b, all).events).toHaveLength(1)
    expect(baseOf(b, all)).toBe(b)
    expect(baseOf(ana, all)).toBe(b)
    expect(baseOf(person({ baseCalendarId: 'x' }), all)).toBeNull()
  })
})

describe('grade e resumo do mês', () => {
  const b = base({ events: [ev('nat', 'Holiday', '2026-12-25')] })
  const ana = person({ events: [ev('fer', 'Vacation', '2026-12-07', '2026-12-11')] })
  const all = [b, ana]

  it('monta semanas completas de domingo a sábado', () => {
    const grid = buildMonthGrid('2026-12-01', ana, all)
    expect(grid.length % 7).toBe(0)
    expect(grid[0].date).toBe('2026-11-29') // 1º de dezembro/2026 é terça
    expect(grid.filter((c) => c.inMonth)).toHaveLength(31)
  })
  it('conta dias úteis, feriados e ausências na semana útil', () => {
    // dez/2026: 23 dias úteis seg–sex; −1 Natal (sex) −5 férias
    expect(monthSummary('2026-12-01', ana, all)).toEqual({ workdays: 17, holidays: 1, absences: 5 })
    expect(monthSummary('2026-12-01', b, all)).toEqual({ workdays: 22, holidays: 1, absences: 0 })
  })
})

describe('status de ausência', () => {
  const ana = person({ events: [ev('a', 'Vacation', '2026-12-07', '2026-12-11'), ev('b', 'Leave', '2027-01-04', '2027-01-05'), ev('h', 'Holiday', '2026-12-01')] })
  it('encontra a ausência em andamento e a próxima, ignorando feriados', () => {
    expect(absenceStatus(ana, '2026-12-08').current?.id).toBe('a')
    expect(absenceStatus(ana, '2026-12-08').next?.id).toBe('b')
    expect(absenceStatus(ana, '2026-11-20')).toMatchObject({ current: null, next: { id: 'a' } })
    expect(absenceStatus(ana, '2027-02-01')).toEqual({ current: null, next: null })
  })
})

describe('conflitos com o cronograma', () => {
  const task = (id: string, over: Partial<ScheduleTask>): ScheduleTask => ({
    id, rowNumber: 1, wbs: id, level: 1, name: `T${id}`, durationDays: 5, start: '2026-12-07', finish: '2026-12-11', percentComplete: 0,
    resourceNames: '', notes: '', isSummary: false, isMilestone: false, status: 'New', columnId: null, predecessors: [], impacts: [],
    baselineStart: null, baselineFinish: null, slackDays: 0, isCritical: false, ...over,
  })
  const res = (id: string, name: string): Resource => ({ id, name, role: '', hourlyRate: 0 })
  const calendars = [base({ events: [ev('nat', 'Holiday', '2026-12-09', '2026-12-09', 'Feriado local')] }), person({ events: [ev('fer', 'Vacation', '2026-12-10', '2026-12-18', 'Férias')] })]

  it('conta os dias úteis da tarefa em que a pessoa está indisponível', () => {
    const [c, ...rest] = findAvailabilityConflicts([task('1', { resourceNames: 'ana, Bia' })], [res('r1', 'Ana'), res('r2', 'Bia')], calendars)
    expect(rest).toEqual([])
    expect(c).toMatchObject({ resourceName: 'Ana', days: 3, first: '2026-12-09', reason: 'Feriado local' }) // 9 (feriado) + 10 e 11 (férias)
  })
  it('ignora resumos, pessoas sem calendário e tarefas sem sobreposição', () => {
    const r = [res('r1', 'Ana'), res('r2', 'Bia')]
    expect(findAvailabilityConflicts([task('1', { resourceNames: 'Bia' })], r, calendars)).toEqual([])
    expect(findAvailabilityConflicts([task('1', { resourceNames: 'Ana', isSummary: true })], r, calendars)).toEqual([])
    expect(findAvailabilityConflicts([task('1', { resourceNames: 'Ana', start: '2026-11-02', finish: '2026-11-06' })], r, calendars)).toEqual([])
  })
})

describe('iniciais', () => {
  it.each([['Ana Souza', 'AS'], ['ana', 'A'], ['  Maria da Silva ', 'MD']])('%s → %s', (name, out) => expect(initialsOf(name)).toBe(out))
})

import { projectDayRules, taskCalendarLabel } from '@/domain/calendars/ProjectCalendar'
import { buildTimeline } from '@/domain/schedules/GanttLayout'
import { buildMonthGrid as taskGrid, tasksOnDay } from '@/domain/schedules/CalendarLayout'

describe('regras de dias do projeto', () => {
  const std = base({ workDays: [1, 2, 3, 4, 5, 6], events: [ev('nat', 'Holiday', '2026-12-25')] })
  it('usa a semana útil e os feriados do calendário padrão', () => {
    const r = projectDayRules([std])
    expect(r.name).toBe('Padrão')
    expect(r.isOff('2026-12-05')).toBe(false) // sábado trabalhado
    expect(r.isOff('2026-12-06')).toBe(true)  // domingo
    expect(r.isOff('2026-12-25')).toBe(true)
    expect(r.isHoliday('2026-12-25')).toBe(true)
  })
  it('sem calendários vale segunda a sexta', () => {
    const r = projectDayRules([])
    expect(r.name).toBe('')
    expect(r.isOff('2026-12-05')).toBe(true)
    expect(r.isOff('2026-12-07')).toBe(false)
  })
})

describe('rótulo do calendário da tarefa', () => {
  const res = (id: string, name: string): Resource => ({ id, name, role: '', hourlyRate: 0 })
  const all = [base(), person()]
  it('cita os calendários individuais ou o padrão', () => {
    expect(taskCalendarLabel('ana, Bia', [res('r1', 'Ana'), res('r2', 'Bia')], all)).toBe('Calendário individual: Ana')
    expect(taskCalendarLabel('Bia', [res('r2', 'Bia')], all)).toBe('Calendário: Padrão')
    expect(taskCalendarLabel('', [], [])).toBe('')
  })
})

describe('cronograma com calendário do projeto', () => {
  const task = (over: Partial<ScheduleTask>): ScheduleTask => ({
    id: '1', rowNumber: 1, wbs: '1', level: 1, name: 'T', durationDays: 5, start: '2026-12-07', finish: '2026-12-11', percentComplete: 0,
    resourceNames: '', notes: '', isSummary: false, isMilestone: false, status: 'New', columnId: null, predecessors: [], impacts: [],
    baselineStart: null, baselineFinish: null, slackDays: 0, isCritical: false, ...over,
  })
  const rules = projectDayRules([base({ workDays: [1, 2, 3, 4, 5, 6], events: [ev('h', 'Holiday', '2026-12-09')] })])

  it('o Gantt sombreia os dias não trabalhados e marca os feriados', () => {
    const t = buildTimeline([task({})], 'day', '2026-12-07', rules)
    const off = (iso: string) => t.weekends.find((w) => w.x === (Date.parse(iso) - Date.parse(t.start)) / 86_400_000 * t.pixelsPerDay)
    expect(off('2026-12-09')?.holiday).toBe(true)
    expect(off('2026-12-12')).toBeUndefined() // sábado trabalhado
    expect(off('2026-12-13')?.holiday).toBe(false)
  })
  it('o calendário do cronograma só conta execução em dias trabalhados', () => {
    expect(tasksOnDay([task({})], '2026-12-09', rules.isOff).running).toHaveLength(0)
    expect(tasksOnDay([task({})], '2026-12-10', rules.isOff).running).toHaveLength(1)
    expect(taskGrid([task({})], '2026-12-01', rules.isOff).find((d) => d.date === '2026-12-12')?.weekend).toBe(false)
  })
})
