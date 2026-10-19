import type { ScmProvider } from './ScmConnection'
import { L, localized, LF, LP } from '../shared/Localization'

export type RepositoryActivityStatus = 'Ok' | 'Empty' | 'NoConnection' | 'Unsupported' | 'Error'

/** Último envio de código ao repositório. */
export interface LastPush {
  /** Instante (UTC, ISO 8601) do envio. */
  at: string
  author: string
  branch: string
  message: string | null
  sha: string | null
}

export interface RepositoryActivity {
  name: string
  url: string
  /** Branch acompanhada, quando o projeto fixou uma; vazio acompanha qualquer branch. */
  branch: string
  provider: ScmProvider | null
  status: RepositoryActivityStatus
  message: string | null
  connectionName: string | null
  lastPush: LastPush | null
}

const MINUTE = 60_000
const HOUR = 60 * MINUTE
const DAY = 24 * HOUR

/** "há 3 dias", "há 2 horas"… para a data do envio. */
export function relativeTime(iso: string, now: Date = new Date()): string {
  const diff = now.getTime() - new Date(iso).getTime()
  if (!Number.isFinite(diff)) return ''
  if (diff < MINUTE) return L('agora há pouco')
  const plural = (n: number, one: string, many: string) => LF('há {n}', { n: LP(n, one, many) })
  if (diff < HOUR) return plural(Math.floor(diff / MINUTE), 'minuto', 'minutos')
  if (diff < DAY) return plural(Math.floor(diff / HOUR), 'hora', 'horas')
  if (diff < 30 * DAY) return plural(Math.floor(diff / DAY), 'dia', 'dias')
  if (diff < 365 * DAY) return plural(Math.floor(diff / (30 * DAY)), 'mês', 'meses')
  return plural(Math.floor(diff / (365 * DAY)), 'ano', 'anos')
}

/** Data e hora locais, ex.: 17/10/2026 11:30. */
export function formatPushDate(iso: string): string {
  const d = new Date(iso)
  if (Number.isNaN(d.getTime())) return '—'
  const p = (n: number) => String(n).padStart(2, '0')
  return `${p(d.getDate())}/${p(d.getMonth() + 1)}/${d.getFullYear()} ${p(d.getHours())}:${p(d.getMinutes())}`
}

/** Dias desde o último envio; serve para destacar repositórios parados. */
export function daysSince(iso: string, now: Date = new Date()): number {
  return Math.max(0, Math.floor((now.getTime() - new Date(iso).getTime()) / DAY))
}

/** O mais recente entre os repositórios que têm envio conhecido. */
export function mostRecentPush(list: RepositoryActivity[]): RepositoryActivity | null {
  return list
    .filter((r) => r.lastPush)
    .sort((a, b) => new Date(b.lastPush!.at).getTime() - new Date(a.lastPush!.at).getTime())[0] ?? null
}

export type ActivityLevel = 'active' | 'attention' | 'stale'

/** Dias sem envio para o repositório sair de "ativo" e para ser considerado parado. */
export const ACTIVITY_LIMITS = { attention: 7, stale: 30 } as const

export const ACTIVITY_LEVEL_LABELS: Record<ActivityLevel, string> = localized({ active: 'Ativo', attention: 'Sem envios recentes', stale: 'Parado' })
export const ACTIVITY_LEVEL_COLORS: Record<ActivityLevel, string> = { active: '#2e9e6b', attention: '#e8a013', stale: '#c9302c' }

export function activityLevel(iso: string, now: Date = new Date()): ActivityLevel {
  const days = daysSince(iso, now)
  return days >= ACTIVITY_LIMITS.stale ? 'stale' : days >= ACTIVITY_LIMITS.attention ? 'attention' : 'active'
}
