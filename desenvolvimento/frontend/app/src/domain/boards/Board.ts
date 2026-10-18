import { openImpacts, topSeverity, type ImpactSeverity } from '../impacts/Impact'
import type { BoardColumnDef, ScheduleTask } from '../schedules/Schedule'

export interface BoardCard {
  id: string
  rowNumber: number
  title: string
  columnId: string | null
  assignees: string[]
  parentId: string | null
  parentName: string | null
  /** Ids de todos os resumos acima do card (para filtrar por "item pai"). */
  ancestorIds: string[]
  start: string
  finish: string
  durationDays: number
  percentComplete: number
  isMilestone: boolean
  /** Impactos em aberto na atividade e a maior severidade entre eles. */
  openImpacts: number
  impactSeverity: ImpactSeverity | null
}

export interface BoardFilters {
  search: string
  parentId: string | null
  assignee: string | null
}

export const emptyFilters = (): BoardFilters => ({ search: '', parentId: null, assignee: null })

export const assigneesOf = (resourceNames: string): string[] =>
  (resourceNames ?? '').split(/[;,]/).map((n) => n.trim()).filter(Boolean)

export function initials(name: string): string {
  const parts = name.trim().split(/\s+/).filter(Boolean)
  if (!parts.length) return '?'
  return (parts.length === 1 ? parts[0].slice(0, 2) : parts[0][0] + parts[parts.length - 1][0]).toUpperCase()
}

/** Cada tarefa-folha (e marco) do cronograma vira um card; resumos viram "item pai". */
export function buildCards(tasks: ScheduleTask[]): BoardCard[] {
  const stack: ScheduleTask[] = []
  const cards: BoardCard[] = []
  for (const t of tasks) {
    while (stack.length && stack[stack.length - 1].level >= t.level) stack.pop()
    if (t.isSummary) {
      stack.push(t)
      continue
    }
    cards.push({
      id: t.id,
      rowNumber: t.rowNumber,
      title: t.name,
      columnId: t.columnId,
      assignees: assigneesOf(t.resourceNames),
      parentId: stack.length ? stack[stack.length - 1].id : null,
      parentName: stack.length ? stack[stack.length - 1].name : null,
      ancestorIds: stack.map((s) => s.id),
      start: t.start,
      finish: t.finish,
      durationDays: t.durationDays,
      percentComplete: t.percentComplete,
      isMilestone: t.isMilestone,
      openImpacts: openImpacts(t.impacts).length,
      impactSeverity: topSeverity(openImpacts(t.impacts)),
    })
  }
  return cards
}

export function filterCards(cards: BoardCard[], f: BoardFilters): BoardCard[] {
  const term = f.search.trim().toLowerCase().replace(/^#/, '')
  return cards.filter((c) => {
    if (f.parentId && !c.ancestorIds.includes(f.parentId)) return false
    if (f.assignee && !c.assignees.includes(f.assignee)) return false
    if (!term) return true
    return (
      c.title.toLowerCase().includes(term) ||
      String(c.rowNumber) === term ||
      (c.parentName ?? '').toLowerCase().includes(term) ||
      c.assignees.some((a) => a.toLowerCase().includes(term))
    )
  })
}

/** Agrupa os cards por coluna (na ordem das colunas); card sem coluna válida vai para a primeira. */
export function groupByColumn(cards: BoardCard[], columns: BoardColumnDef[]): Record<string, BoardCard[]> {
  const groups: Record<string, BoardCard[]> = Object.fromEntries(columns.map((c) => [c.id, []]))
  for (const card of cards) {
    const key = card.columnId && groups[card.columnId] ? card.columnId : columns[0]?.id
    if (key) groups[key].push(card)
  }
  return groups
}

export function allAssignees(cards: BoardCard[]): string[] {
  return [...new Set(cards.flatMap((c) => c.assignees))].sort((a, b) => a.localeCompare(b, 'pt-BR'))
}

/** Resumos com o caminho completo ("Fase / Subfase"), para o filtro de item pai. */
export function parentOptions(tasks: ScheduleTask[]): { id: string; label: string }[] {
  const stack: ScheduleTask[] = []
  const options: { id: string; label: string }[] = []
  for (const t of tasks) {
    while (stack.length && stack[stack.length - 1].level >= t.level) stack.pop()
    if (!t.isSummary) continue
    stack.push(t)
    options.push({ id: t.id, label: stack.map((s) => s.name).join(' / ') })
  }
  return options
}

/** Último filho direto do resumo: um novo card criado "dentro" dele entra logo após este. */
export function lastChildId(tasks: ScheduleTask[], parentId: string): string | null {
  const idx = tasks.findIndex((t) => t.id === parentId)
  if (idx < 0) return null
  const level = tasks[idx].level
  let last: string | null = null
  for (let i = idx + 1; i < tasks.length && tasks[i].level > level; i++) if (tasks[i].level === level + 1) last = tasks[i].id
  return last
}
