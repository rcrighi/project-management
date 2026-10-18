import { addWorkdays, dateRange, isWeekend, mondayOf } from '../schedules/dates'
import type { ScheduleTask } from '../schedules/Schedule'
import { HOURS_PER_DAY, splitResourceNames, type Resource } from './Resource'

/**
 * Nivelamento de recursos. Segue o mesmo modelo do custo: cada pessoa citada numa tarefa trabalha
 * {@link HOURS_PER_DAY} h por dia útil da tarefa, ou seja, ocupa 100% do seu dia. Duas tarefas
 * simultâneas para a mesma pessoa somam 200% — acima da capacidade.
 */

export interface LevelingTask {
  id: string
  rowNumber: number
  name: string
  start: string
  finish: string
  /** Dias úteis em que a tarefa ocupa seus recursos. */
  days: string[]
  isCritical: boolean
  slackDays: number
  percentComplete: number
  /** Nomes (como escritos no cronograma). */
  people: string[]
}

export interface OverloadPeriod { start: string; finish: string; days: number; peak: number }
export interface WeekCell { week: string; /** Pico de alocação da semana, em % da capacidade. */ peak: number; overDays: number }

export interface PersonLoad {
  key: string
  name: string
  role: string
  hourlyRate: number
  registered: boolean
  tasks: LevelingTask[]
  cells: WeekCell[]
  /** Maior alocação diária, em % da capacidade (0 sem tarefas). */
  peak: number
  /** Dias úteis acima da capacidade. */
  overDays: number
  periods: OverloadPeriod[]
  isOverloaded: boolean
}

export interface Suggestion {
  id: string
  taskId: string
  taskName: string
  rowNumber: number
  start: string
  finish: string
  workdays: number
  fromKey: string
  from: string
  to: string
  toRole: string
  /** Dias úteis de sobrecarga de `from` que a troca elimina. */
  relievedDays: number
  /** Maior alocação de `to` durante a tarefa, depois da troca (% da capacidade). */
  targetPeakAfter: number
  sameRole: boolean
  /** Variação do custo da tarefa ao trocar de recurso (pode ser negativa). */
  costDelta: number
}

export interface Unresolved {
  key: string
  name: string
  /** Dias ainda acima da capacidade depois de aplicar todas as sugestões. */
  remainingDays: number
  periods: OverloadPeriod[]
}

export interface LevelingReport {
  weeks: string[]
  /** Situação atual. */
  current: PersonLoad[]
  /** Situação projetada depois de aplicar todas as sugestões. */
  projected: PersonLoad[]
  overloaded: PersonLoad[]
  suggestions: Suggestion[]
  unresolved: Unresolved[]
  tasksInConflict: number
  totalOverDays: number
  peak: number
  /** Capacidade, em tarefas simultâneas por pessoa. */
  capacity: number
}

export const keyOf = (name: string) => name.trim().toLowerCase()

/** Tarefas que ocupam pessoas: folhas, com duração, ainda não concluídas e com recurso vinculado. */
export function levelingTasks(all: ScheduleTask[]): LevelingTask[] {
  const out: LevelingTask[] = []
  for (const t of all) {
    if (t.isSummary || t.isMilestone || t.durationDays <= 0 || t.percentComplete >= 100) continue
    const people = splitResourceNames(t.resourceNames)
    if (!people.length) continue
    const days = dateRange(t.start, t.finish).filter((d) => !isWeekend(d))
    if (!days.length) continue
    out.push({ id: t.id, rowNumber: t.rowNumber, name: t.name, start: t.start, finish: t.finish, days, isCritical: t.isCritical, slackDays: t.slackDays ?? 0, percentComplete: t.percentComplete, people })
  }
  return out
}

type Assignment = Map<string, string[]>
type Daily = Map<string, Map<string, number>>

const assignmentOf = (tasks: LevelingTask[]): Assignment => new Map(tasks.map((t) => [t.id, t.people.map(keyOf)]))

function dailyLoads(tasks: LevelingTask[], assign: Assignment): Daily {
  const daily: Daily = new Map()
  for (const t of tasks) {
    for (const person of assign.get(t.id) ?? []) {
      const days = daily.get(person) ?? new Map<string, number>()
      for (const d of t.days) days.set(d, (days.get(d) ?? 0) + 1)
      daily.set(person, days)
    }
  }
  return daily
}

const overDates = (days: Map<string, number> | undefined, capacity: number) =>
  days ? [...days].filter(([, n]) => n > capacity).map(([d]) => d).sort() : []

function periodsOf(days: Map<string, number> | undefined, capacity: number): OverloadPeriod[] {
  const dates = overDates(days, capacity)
  const periods: OverloadPeriod[] = []
  for (const d of dates) {
    const last = periods[periods.length - 1]
    const n = days!.get(d)!
    if (last && addWorkdays(last.finish, 1) === d) { last.finish = d; last.days++; last.peak = Math.max(last.peak, n) }
    else periods.push({ start: d, finish: d, days: 1, peak: n })
  }
  return periods.map((p) => ({ ...p, peak: Math.round((p.peak / capacity) * 100) }))
}

function weeksOf(tasks: LevelingTask[]): string[] {
  if (!tasks.length) return []
  const first = tasks.reduce((m, t) => (t.start < m ? t.start : m), tasks[0].start)
  const last = tasks.reduce((m, t) => (t.finish > m ? t.finish : m), tasks[0].finish)
  const weeks: string[] = []
  for (let w = mondayOf(first); w <= last; w = addWorkdays(w, 5)) weeks.push(w)
  return weeks
}

function buildPeople(tasks: LevelingTask[], assign: Assignment, resources: Resource[], weeks: string[], capacity: number): PersonLoad[] {
  const daily = dailyLoads(tasks, assign)
  const taskById = new Map(tasks.map((t) => [t.id, t]))
  const info = new Map<string, { name: string; role: string; hourlyRate: number; registered: boolean }>()
  for (const r of resources) info.set(keyOf(r.name), { name: r.name, role: r.role, hourlyRate: r.hourlyRate, registered: true })
  for (const t of tasks) for (const n of t.people) if (!info.has(keyOf(n))) info.set(keyOf(n), { name: n, role: '', hourlyRate: 0, registered: false })

  const tasksOf = new Map<string, LevelingTask[]>()
  for (const [id, keys] of assign) for (const k of keys) tasksOf.set(k, [...(tasksOf.get(k) ?? []), taskById.get(id)!])

  const people = [...info].map(([key, i]): PersonLoad => {
    const days = daily.get(key)
    const perWeek = new Map<string, WeekCell>(weeks.map((w) => [w, { week: w, peak: 0, overDays: 0 }]))
    for (const [d, n] of days ?? []) {
      const cell = perWeek.get(mondayOf(d))
      if (!cell) continue
      cell.peak = Math.max(cell.peak, Math.round((n / capacity) * 100))
      if (n > capacity) cell.overDays++
    }
    const peak = days ? Math.round((Math.max(0, ...days.values()) / capacity) * 100) : 0
    const over = overDates(days, capacity).length
    return { key, ...i, tasks: tasksOf.get(key) ?? [], cells: [...perWeek.values()], peak, overDays: over, periods: periodsOf(days, capacity), isOverloaded: over > 0 }
  })
  return people.sort((a, b) => b.overDays - a.overDays || b.peak - a.peak || a.name.localeCompare(b.name, 'pt-BR'))
}

/** Ordem em que as tarefas de uma pessoa sobrecarregada são oferecidas para troca: as que menos custam ao prazo. */
const movability = (a: LevelingTask, b: LevelingTask) =>
  Number(a.isCritical) - Number(b.isCritical)
  || Number(a.percentComplete > 0) - Number(b.percentComplete > 0)
  || b.slackDays - a.slackDays
  || a.days.length - b.days.length

/**
 * Detecta pessoas alocadas acima da capacidade e sugere trocas de recurso que eliminam a sobrecarga.
 * A sugestão leva a tarefa para quem está livre durante todo o período dela, preferindo a mesma função.
 * Tarefas críticas e já iniciadas só são movidas depois das demais.
 */
export function analyzeLeveling(schedule: ScheduleTask[], resources: Resource[], capacity = 1): LevelingReport {
  const tasks = levelingTasks(schedule)
  const weeks = weeksOf(tasks)
  const assign = assignmentOf(tasks)
  const current = buildPeople(tasks, assign, resources, weeks, capacity)
  const planned: Assignment = new Map([...assign].map(([id, keys]) => [id, [...keys]]))
  const daily = dailyLoads(tasks, planned)
  const rateOf = new Map(resources.map((r) => [keyOf(r.name), r]))
  const taskById = new Map(tasks.map((t) => [t.id, t]))
  const suggestions: Suggestion[] = []
  const unresolved: Unresolved[] = []

  const loadOn = (key: string, task: LevelingTask) => task.days.map((d) => daily.get(key)?.get(d) ?? 0)

  for (const person of current.filter((p) => p.isOverloaded)) {
    for (;;) {
      const over = new Set(overDates(daily.get(person.key), capacity))
      if (!over.size) break
      const candidates = [...planned].filter(([, keys]) => keys.includes(person.key)).map(([id]) => taskById.get(id)!)
        .filter((t) => t.days.some((d) => over.has(d))).sort(movability)

      let moved = false
      for (const task of candidates) {
        const on = new Set(planned.get(task.id))
        const options = resources
          .filter((r) => !on.has(keyOf(r.name)))
          .map((r) => ({ r, loads: loadOn(keyOf(r.name), task) }))
          .filter((o) => o.loads.every((n) => n + 1 <= capacity))
          .map((o) => ({ ...o, sameRole: !!person.role && keyOf(o.r.role) === keyOf(person.role), avg: o.loads.reduce((s, n) => s + n, 0) / o.loads.length }))
          .sort((a, b) => Number(b.sameRole) - Number(a.sameRole) || a.avg - b.avg || a.r.hourlyRate - b.r.hourlyRate || a.r.name.localeCompare(b.r.name, 'pt-BR'))
        const best = options[0]
        if (!best) continue

        const relieved = task.days.filter((d) => over.has(d)).length
        const toKey = keyOf(best.r.name)
        planned.set(task.id, planned.get(task.id)!.map((k) => (k === person.key ? toKey : k)))
        for (const d of task.days) {
          daily.get(person.key)!.set(d, daily.get(person.key)!.get(d)! - 1)
          const target = daily.get(toKey) ?? new Map<string, number>()
          target.set(d, (target.get(d) ?? 0) + 1)
          daily.set(toKey, target)
        }
        suggestions.push({
          id: `${task.id}:${toKey}`, taskId: task.id, taskName: task.name, rowNumber: task.rowNumber, start: task.start, finish: task.finish, workdays: task.days.length,
          fromKey: person.key, from: person.name, to: best.r.name, toRole: best.r.role, relievedDays: relieved,
          targetPeakAfter: Math.round(((Math.max(...best.loads) + 1) / capacity) * 100), sameRole: best.sameRole,
          costDelta: task.days.length * HOURS_PER_DAY * (best.r.hourlyRate - (rateOf.get(person.key)?.hourlyRate ?? 0)),
        })
        moved = true
        break
      }
      if (!moved) {
        unresolved.push({ key: person.key, name: person.name, remainingDays: over.size, periods: periodsOf(daily.get(person.key), capacity) })
        break
      }
    }
  }

  const projected = buildPeople(tasks, planned, resources, weeks, capacity)
  const conflicting = new Set<string>()
  for (const p of current) if (p.isOverloaded) {
    const over = new Set(overDates(dailyLoads(tasks, assign).get(p.key), capacity))
    for (const t of p.tasks) if (t.days.some((d) => over.has(d))) conflicting.add(t.id)
  }
  return {
    weeks, current, projected, suggestions, unresolved, capacity,
    overloaded: current.filter((p) => p.isOverloaded),
    tasksInConflict: conflicting.size,
    totalOverDays: current.reduce((s, p) => s + p.overDays, 0),
    peak: current.reduce((m, p) => Math.max(m, p.peak), 0),
  }
}

/** Troca `from` por `to` nos nomes de recurso de uma tarefa (sem repetir nomes). */
export function reassignNames(names: string[], fromKey: string, to: string): string[] {
  const swapped = names.map((n) => (keyOf(n) === fromKey ? to : n))
  const seen = new Set<string>()
  return swapped.filter((n) => !seen.has(keyOf(n)) && !!seen.add(keyOf(n)))
}
