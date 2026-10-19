import { addDays, dayOfWeek, isWeekend, monthStart } from './dates'
import type { ScheduleTask } from './Schedule'

export interface CalendarDay {
  date: string
  inMonth: boolean
  weekend: boolean
  /** Tarefas que terminam neste dia (entregas). */
  due: ScheduleTask[]
  /** Tarefas em andamento no dia útil (iniciaram e ainda não chegaram ao término). */
  running: ScheduleTask[]
}

/** Primeiro dia da grade: o domingo da semana que contém o dia 1 do mês. */
const gridStart = (month: string): string => addDays(monthStart(month), -dayOfWeek(monthStart(month)))

export const shiftMonth = (month: string, delta: number): string => {
  const [y, m] = month.split('-').map(Number)
  const d = new Date(Date.UTC(y, m - 1 + delta, 1))
  return d.toISOString().slice(0, 10)
}

/** Atividades de um dia: entregas (término no dia) e execução (dentro do intervalo, em dia útil). */
export function tasksOnDay(tasks: ScheduleTask[], date: string, isOff: (iso: string) => boolean = isWeekend): { due: ScheduleTask[]; running: ScheduleTask[] } {
  const due: ScheduleTask[] = []
  const running: ScheduleTask[] = []
  for (const t of tasks) {
    if (t.isSummary) continue
    if (t.finish === date) due.push(t)
    else if (t.start <= date && date < t.finish && !isOff(date)) running.push(t)
  }
  return { due, running }
}

/** Grade do mês: 6 semanas (42 dias) começando no domingo, com as atividades de cada dia. */
export function buildMonthGrid(tasks: ScheduleTask[], month: string, isOff: (iso: string) => boolean = isWeekend): CalendarDay[] {
  const first = gridStart(month)
  const m = month.slice(0, 7)
  return Array.from({ length: 42 }, (_, i) => {
    const date = addDays(first, i)
    return { date, inMonth: date.slice(0, 7) === m, weekend: isOff(date), ...tasksOnDay(tasks, date, isOff) }
  })
}

export type CalendarTone = 'done' | 'overdue' | 'active' | 'pending'

export function toneOf(t: ScheduleTask, today: string): CalendarTone {
  if (t.percentComplete >= 100) return 'done'
  if (t.finish < today) return 'overdue'
  return t.percentComplete > 0 || t.start <= today ? 'active' : 'pending'
}
