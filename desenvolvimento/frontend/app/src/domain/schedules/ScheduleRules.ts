import { DomainError } from '../shared/DomainError'
import type { Dependency, DependencyInput, DependencyType, ScheduleTask } from './Schedule'
import { MAX_DURATION_DAYS } from './Schedule'
import { L, LF } from '../shared/Localization'

/** "5", "5d", "5 dias" → 5. */
export function parseDuration(text: string): number {
  const m = /^\s*(\d+)\s*(d|dia|dias)?\s*$/i.exec(text ?? '')
  if (!m) throw new DomainError(L('Duração inválida. Informe a quantidade de dias, por exemplo 5 ou 5d.'))
  const days = Number(m[1])
  if (days > MAX_DURATION_DAYS) throw new DomainError(LF('A duração deve estar entre 0 e {MAX_DURATION_DAYS} dias.', { MAX_DURATION_DAYS }))
  return days
}

export const formatDuration = (days: number): string => (days === 0 ? L('0 dia') : `${days} ${days === 1 ? 'dia' : 'dias'}`)

const SUFFIX: Record<DependencyType, string> = { FS: '', SS: 'SS', FF: 'FF', SF: 'SF' }

/** [{2, FS, 0}, {3, SS, 1}] → "2; 3SS+1d" (FS é o padrão e não aparece). */
export function formatPredecessors(deps: Dependency[]): string {
  return deps
    .map((d) => `${d.rowNumber}${SUFFIX[d.type]}${d.lagDays ? `${d.lagDays > 0 ? '+' : '-'}${Math.abs(d.lagDays)}d` : ''}`)
    .join('; ')
}

/** "2; 3SS+1d; 4FF-2d" → vínculos por id de tarefa. Lança DomainError para entradas inválidas. */
export function parsePredecessors(text: string, tasks: ScheduleTask[], selfId: string): DependencyInput[] {
  const seen = new Set<string>()
  return (text ?? '')
    .split(/[;,]/)
    .map((p) => p.trim())
    .filter(Boolean)
    .map((part) => {
      const m = /^(\d+)\s*(FS|SS|FF|SF)?\s*(?:([+-])\s*(\d+)\s*d?)?$/i.exec(part)
      if (!m) throw new DomainError(LF('Predecessora inválida: "{part}". Use o formato 2, 3SS+1d ou 4FF-2d.', { part }))
      const row = Number(m[1])
      const task = tasks.find((t) => t.rowNumber === row)
      if (!task) throw new DomainError(LF('A tarefa {row} não existe.', { row }))
      if (task.id === selfId) throw new DomainError(L('Uma tarefa não pode ser predecessora de si mesma.'))
      if (seen.has(task.id)) throw new DomainError(LF('Predecessora repetida: {row}.', { row }))
      seen.add(task.id)
      const lag = m[3] ? (m[3] === '-' ? -1 : 1) * Number(m[4]) : 0
      if (Math.abs(lag) > 365) throw new DomainError(L('A defasagem deve estar entre -365 e 365 dias.'))
      return { taskId: task.id, type: (m[2] ?? 'FS').toUpperCase() as DependencyType, lagDays: lag }
    })
}

export function validatePercent(value: number): number {
  if (!Number.isInteger(value) || value < 0 || value > 100) throw new DomainError(L('O percentual concluído deve estar entre 0 e 100.'))
  return value
}

export function validateTaskName(name: string): string {
  const trimmed = (name ?? '').trim()
  if (!trimmed) throw new DomainError(L('O nome da tarefa é obrigatório.'))
  if (trimmed.length > 200) throw new DomainError(L('O nome da tarefa deve ter no máximo 200 caracteres.'))
  return trimmed
}

/** Linhas visíveis quando há resumos recolhidos (as subtarefas de um resumo recolhido ficam ocultas). */
export function visibleTasks(tasks: ScheduleTask[], collapsed: ReadonlySet<string>): ScheduleTask[] {
  const result: ScheduleTask[] = []
  let hideBelow: number | null = null
  for (const t of tasks) {
    if (hideBelow !== null) {
      if (t.level > hideBelow) continue
      hideBelow = null
    }
    result.push(t)
    if (t.isSummary && collapsed.has(t.id)) hideBelow = t.level
  }
  return result
}

/** Nome da tarefa-resumo (fase) imediatamente acima da tarefa, ou nulo se ela está no nível mais alto. */
export function parentNameOf(tasks: ScheduleTask[], taskId: string): string | null {
  const idx = tasks.findIndex((t) => t.id === taskId)
  if (idx <= 0) return null
  for (let i = idx - 1; i >= 0; i--) if (tasks[i].level < tasks[idx].level) return tasks[i].name
  return null
}
