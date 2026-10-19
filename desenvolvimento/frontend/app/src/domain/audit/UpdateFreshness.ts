import { AUDIT_ACTION_LABELS, type AuditEntry } from './Audit'
import type { TaskInsight } from '../insights/ProjectAnalytics'
import { diffDays, todayISO } from '../schedules/dates'
import { localized } from '../shared/Localization'

export type Freshness = 'fresh' | 'stale' | 'critical' | 'unknown'

/** Dias sem atualização a partir dos quais o dado é considerado desatualizado / crítico. */
export const FRESHNESS_LIMITS = { stale: 3, critical: 7 }

export const FRESHNESS_LABELS: Record<Freshness, string> = localized({
  fresh: 'Em dia',
  stale: 'Desatualizado',
  critical: 'Crítico',
  unknown: 'Sem registro',
})

export const FRESHNESS_COLORS: Record<Freshness, string> = {
  fresh: '#2e9e6b',
  stale: '#e8a013',
  critical: '#c9302c',
  unknown: '#6f6962',
}

export interface TaskUpdateStatus {
  insight: TaskInsight
  /** Última alteração feita por uma pessoa nesta atividade (nula se nunca houve registro). */
  last: AuditEntry | null
  daysSince: number | null
  freshness: Freshness
}

export interface ProjectUpdates {
  last: AuditEntry | null
  daysSince: number | null
  freshness: Freshness
  /** Atividades em execução ou atrasadas, da mais desatualizada para a mais recente. */
  monitored: TaskUpdateStatus[]
  /** Das monitoradas, as que passaram do limite sem atualização. */
  stale: TaskUpdateStatus[]
  inProgress: number
  overdue: number
  /** Alterações mais recentes do projeto (sem os recálculos automáticos). */
  recent: AuditEntry[]
}

export function freshnessOf(days: number | null): Freshness {
  if (days === null) return 'unknown'
  if (days >= FRESHNESS_LIMITS.critical) return 'critical'
  if (days >= FRESHNESS_LIMITS.stale) return 'stale'
  return 'fresh'
}

/** Dias corridos entre a data (local) do registro e hoje. */
export function daysSince(at: string, today: string): number {
  return Math.max(0, diffDays(today, todayISO(new Date(at))))
}

export const describeEntry = (e: AuditEntry): string => `${AUDIT_ACTION_LABELS[e.action]} — ${e.taskName}`

/** Está sendo executada: já tem andamento ou está ativa no board, e ainda não terminou. */
const inExecution = (i: TaskInsight) =>
  (i.health === 'onTrack' || i.health === 'risk') && (i.task.percentComplete > 0 || i.task.status === 'Active')

/**
 * Cruza as atividades em execução ou atrasadas com o histórico de alterações do projeto.
 * Recálculos automáticos não contam como atualização: só mudanças feitas por pessoas.
 */
export function analyzeUpdates(insights: TaskInsight[], history: AuditEntry[], today: string): ProjectUpdates {
  const human = history.filter((e) => e.action !== 'Recalculated').sort((a, b) => b.at.localeCompare(a.at))
  const lastByTask = new Map<string, AuditEntry>()
  for (const e of human) if (!lastByTask.has(e.taskId)) lastByTask.set(e.taskId, e)

  const monitored = insights
    .filter((i) => !i.task.isSummary && (i.health === 'overdue' || inExecution(i)))
    .map((insight): TaskUpdateStatus => {
      const last = lastByTask.get(insight.task.id) ?? null
      const days = last ? daysSince(last.at, today) : null
      return { insight, last, daysSince: days, freshness: freshnessOf(days) }
    })
    .sort((a, b) => (b.daysSince ?? Infinity) - (a.daysSince ?? Infinity) || a.insight.task.rowNumber - b.insight.task.rowNumber)

  const last = human[0] ?? null
  const days = last ? daysSince(last.at, today) : null
  return {
    last,
    daysSince: days,
    freshness: freshnessOf(days),
    monitored,
    stale: monitored.filter((m) => m.freshness !== 'fresh'),
    inProgress: monitored.filter((m) => m.insight.health !== 'overdue').length,
    overdue: monitored.filter((m) => m.insight.health === 'overdue').length,
    recent: human.slice(0, 8),
  }
}
