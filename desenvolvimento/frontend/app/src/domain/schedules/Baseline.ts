import type { Schedule, ScheduleTask } from './Schedule'
import { dayOfWeek, diffDays } from './dates'
import { L } from '../shared/Localization'

/** Dias úteis (seg–sex) de `from` até `to`: positivo se `to` é depois, negativo se antes. */
export function workdaysBetween(from: string, to: string): number {
  const sign = to >= from ? 1 : -1
  const [a, b] = sign === 1 ? [from, to] : [to, from]
  const days = diffDays(b, a)
  let count = 0
  for (let i = 1; i <= days; i++) if (![0, 6].includes((dayOfWeek(a) + i) % 7)) count++
  return sign * count
}

export const hasBaseline = (t: ScheduleTask): boolean => !!t.baselineStart && !!t.baselineFinish

/** Variação do término em dias úteis (positivo = atrasada em relação à baseline); nulo se a tarefa não tem baseline. */
export function finishVariance(t: ScheduleTask): number | null {
  return hasBaseline(t) ? workdaysBetween(t.baselineFinish!, t.finish) : null
}

export function startVariance(t: ScheduleTask): number | null {
  return hasBaseline(t) ? workdaysBetween(t.baselineStart!, t.start) : null
}

/** "+3 d", "−2 d" ou "no prazo". */
export function formatVariance(days: number | null): string {
  if (days === null) return '—'
  if (days === 0) return L('no prazo')
  return `${days > 0 ? '+' : '−'}${Math.abs(days)} d`
}

export interface BaselineSummary {
  /** Variação do término do projeto em dias úteis; nulo sem baseline. */
  finishVariance: number | null
  /** Tarefas (folhas) já mais tardias que a baseline. */
  lateTasks: number
  criticalTasks: number
}

export function summarize(schedule: Schedule): BaselineSummary {
  const leaves = schedule.tasks.filter((t) => !t.isSummary)
  const withBase = schedule.tasks.filter(hasBaseline)
  const baseFinish = withBase.reduce<string | null>((m, t) => (m === null || t.baselineFinish! > m ? t.baselineFinish! : m), null)
  const finish = schedule.finish
  return {
    finishVariance: schedule.hasBaseline && baseFinish && finish ? workdaysBetween(baseFinish, finish) : null,
    lateTasks: leaves.filter((t) => (finishVariance(t) ?? 0) > 0).length,
    criticalTasks: leaves.filter((t) => t.isCritical).length,
  }
}
