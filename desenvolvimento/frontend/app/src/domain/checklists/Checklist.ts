import { DomainError } from '../shared/DomainError'
import { L, LF, localized } from '../shared/Localization'

export type ChecklistStatus = 'Todo' | 'Doing' | 'Done'

export const CHECKLIST_STATUSES: ChecklistStatus[] = ['Todo', 'Doing', 'Done']

export const CHECKLIST_STATUS_LABELS: Record<ChecklistStatus, string> = localized({ Todo: 'A fazer', Doing: 'Em andamento', Done: 'Concluída' })

export const MAX_CHECKLIST_TITLE = 200

/** Sub-tarefa em formato de checklist, dentro de uma tarefa. */
export interface ChecklistItem {
  id: string
  taskId: string
  title: string
  status: ChecklistStatus
  position: number
  createdAt: string
  createdBy: string
  startedAt: string | null
  completedAt: string | null
}

export interface ChecklistInput {
  title: string
  status: ChecklistStatus
}

export function validateChecklistInput(input: ChecklistInput): ChecklistInput {
  const title = (input.title ?? '').trim()
  if (!title) throw new DomainError(L('Informe o título da sub-tarefa.'))
  if (title.length > MAX_CHECKLIST_TITLE) throw new DomainError(LF('O título da sub-tarefa deve ter no máximo {MAX_CHECKLIST_TITLE} caracteres.', { MAX_CHECKLIST_TITLE }))
  return { ...input, title }
}

export interface ChecklistProgress {
  total: number
  done: number
  doing: number
  todo: number
  percent: number
}

export function checklistProgress(items: ChecklistItem[]): ChecklistProgress {
  const done = items.filter((i) => i.status === 'Done').length
  const doing = items.filter((i) => i.status === 'Doing').length
  return { total: items.length, done, doing, todo: items.length - done - doing, percent: items.length ? Math.round((done / items.length) * 100) : 0 }
}

/** Tempo entre o início e a conclusão em linguagem curta ("35 min", "2 h 10 min", "3 d 4 h"); null se ainda não terminou. */
export function elapsedLabel(item: Pick<ChecklistItem, 'startedAt' | 'completedAt'>): string | null {
  if (!item.startedAt || !item.completedAt) return null
  const minutes = Math.max(0, Math.round((Date.parse(item.completedAt) - Date.parse(item.startedAt)) / 60000))
  if (minutes < 1) return L('menos de 1 min')
  if (minutes < 60) return `${minutes} min`
  const hours = Math.floor(minutes / 60)
  if (hours < 24) return minutes % 60 ? `${hours} h ${minutes % 60} min` : `${hours} h`
  const days = Math.floor(hours / 24)
  return hours % 24 ? `${days} d ${hours % 24} h` : `${days} d`
}

/** Data e hora curtas para a linha do tempo ("19/10 14:32"; com o ano se não for o corrente). */
export function stampLabel(iso: string, now = new Date()): string {
  const d = new Date(iso)
  const p = (n: number) => String(n).padStart(2, '0')
  const year = d.getFullYear() === now.getFullYear() ? '' : `/${d.getFullYear()}`
  return `${p(d.getDate())}/${p(d.getMonth() + 1)}${year} ${p(d.getHours())}:${p(d.getMinutes())}`
}
