import { DomainError } from '../shared/DomainError'
import { ALL_CATEGORIES, type NotificationCategory } from './ProjectNotifications'
import { L, LF, localized } from '../shared/Localization'

/** Limites aceitos pelo servidor (iguais aos das regras de alerta). */
export const DUE_SOON_LIMITS = { min: 0, max: 30 } as const
export const STALE_LIMITS = { min: 1, max: 365 } as const
/** Dias úteis sem atualização de uma atividade em execução (acompanhamento). */
export const TASK_UPDATE_LIMITS = { min: 1, max: 30 } as const

export interface ProjectNotificationSettings {
  projectId: string
  projectName: string
  /** Desligado, nenhum grupo de signatários do projeto recebe e-mail (menções diretas continuam sendo enviadas). */
  emailEnabled: boolean
  /** Tipos de alteração que podem gerar aviso neste projeto. */
  categories: NotificationCategory[]
  /** Dias de antecedência para "a vencer"; nulo usa o padrão do sistema. */
  dueSoonDays: number | null
  /** Dias sem atualização para o projeto ser alertado como parado; nulo usa o padrão do sistema. */
  staleDays: number | null
  /**
   * Dias úteis sem atualização de acompanhamento a partir dos quais uma atividade em execução entra no alerta e no lembrete por e-mail.
   * Nulo desliga o acompanhamento de atividades.
   */
  taskUpdateDays: number | null
  defaultDueSoonDays: number
  defaultStaleDays: number
  defaultTaskUpdateDays: number
  /** Último dia em que o lembrete diário foi enviado (AAAA-MM-DD). */
  lastTaskUpdateReminderOn: string | null
  /** Nunca foi salva: valem os padrões. */
  isDefault: boolean
  updatedAt: string | null
}

export interface ProjectNotificationSettingsInput {
  emailEnabled: boolean
  categories: NotificationCategory[]
  dueSoonDays: number | null
  staleDays: number | null
  taskUpdateDays: number | null
}

export const toInput = (s: ProjectNotificationSettings): ProjectNotificationSettingsInput => ({
  emailEnabled: s.emailEnabled, categories: [...s.categories], dueSoonDays: s.dueSoonDays, staleDays: s.staleDays, taskUpdateDays: s.taskUpdateDays ?? null,
})

const sameSet = (a: NotificationCategory[], b: NotificationCategory[]) => a.length === b.length && a.every((c) => b.includes(c))

/** Há alterações ainda não salvas? */
export function isDirty(saved: ProjectNotificationSettingsInput, draft: ProjectNotificationSettingsInput): boolean {
  return saved.emailEnabled !== draft.emailEnabled || saved.dueSoonDays !== draft.dueSoonDays || saved.staleDays !== draft.staleDays || (saved.taskUpdateDays ?? null) !== (draft.taskUpdateDays ?? null) || !sameSet(saved.categories, draft.categories)
}

/** Mantém as categorias na ordem canônica e sem repetição. */
export const normalizeCategories = (list: NotificationCategory[]): NotificationCategory[] => ALL_CATEGORIES.filter((c) => list.includes(c))

export function validateProjectNotificationSettings(input: ProjectNotificationSettingsInput): ProjectNotificationSettingsInput {
  const check = (value: number | null, limits: { min: number; max: number }, label: string) => {
    if (value === null) return null
    if (!Number.isInteger(value) || value < limits.min || value > limits.max) throw new DomainError(LF('{label} deve ser um número inteiro entre {min} e {max}.', { label, min: limits.min, max: limits.max }))
    return value
  }
  return {
    emailEnabled: input.emailEnabled,
    categories: normalizeCategories(input.categories),
    dueSoonDays: check(input.dueSoonDays, DUE_SOON_LIMITS, L('Os dias de antecedência')),
    staleDays: check(input.staleDays, STALE_LIMITS, L('Os dias sem atualização')),
    taskUpdateDays: check(input.taskUpdateDays ?? null, TASK_UPDATE_LIMITS, L('Os dias úteis sem acompanhamento da atividade')),
  }
}

export type NotificationState = 'off' | 'partial' | 'all'

/** Resumo do que o projeto notifica, para o cabeçalho do painel. */
export function notificationState(input: ProjectNotificationSettingsInput): NotificationState {
  if (!input.emailEnabled || input.categories.length === 0) return 'off'
  return input.categories.length === ALL_CATEGORIES.length ? 'all' : 'partial'
}

export const STATE_LABELS: Record<NotificationState, string> = localized({ off: 'Pausadas', partial: 'Parcial', all: 'Tudo ativo' })

/** "3 dias", "1 dia" ou "no próprio dia". */
export const daysLabel = (days: number): string => (days === 0 ? L('no próprio dia') : days === 1 ? L('1 dia') : `${days} dias`)

/** Atividade em execução que está sem atualização de acompanhamento. */
export interface TaskUpdateItem {
  taskId: string
  rowNumber: number
  name: string
  resources: string | null
  start: string
  finish: string
  percentComplete: number
  /** Dia da última atualização (AAAA-MM-DD); nulo se nunca houve (vale o início previsto). */
  lastUpdate: string | null
  idleWorkdays: number
}

export interface TaskUpdateReport {
  projectId: string
  projectName: string
  /** Limite (dias úteis) usado na consulta. */
  days: number
  items: TaskUpdateItem[]
  /** Quantas atividades estão em execução (as que precisam de acompanhamento hoje). */
  inExecution: number
}

export interface TaskUpdateReminderResult {
  tasks: number
  skipped: boolean
  skipReason: string | null
  recipients: number
  delivered: number
  failed: number
}

export const workdaysLabel = (days: number): string => (days === 1 ? L('1 dia útil') : LF('{days} dias úteis', { days }))
