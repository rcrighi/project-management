import { openImpacts, topSeverity, type ImpactSeverity } from '../impacts/Impact'
import { todayISO } from '../schedules/dates'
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
  /** Card de fase (resumo): acompanhamento somente leitura, com o andamento das tarefas dentro dela. */
  isPhase: boolean
  taskCount: number
  doneCount: number
  /** Tarefas da fase com prazo vencido e ainda não concluídas. */
  lateCount: number
  /** Tarefas da fase em risco de atraso (ainda no prazo, mas evoluindo abaixo do esperado). */
  riskCount: number
}

export type BoardMode = 'tasks' | 'phases'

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
      isPhase: false,
      taskCount: 0,
      doneCount: 0,
      lateCount: 0,
      riskCount: 0,
    })
  }
  return cards
}

/** Cada fase (resumo) vira um card, sem as tarefas; a coluna vem do andamento calculado das tarefas dentro dela. */
export function buildPhaseCards(tasks: ScheduleTask[], columns: BoardColumnDef[]): BoardCard[] {
  const today = todayISO()
  const stack: ScheduleTask[] = []
  const cards: BoardCard[] = []
  tasks.forEach((t, index) => {
    while (stack.length && stack[stack.length - 1].level >= t.level) stack.pop()
    if (!t.isSummary) return
    const leaves: ScheduleTask[] = []
    for (let i = index + 1; i < tasks.length && tasks[i].level > t.level; i++) if (!tasks[i].isSummary) leaves.push(tasks[i])
    const category = t.percentComplete >= 100 ? 'Closed' : t.percentComplete > 0 ? 'Active' : 'New'
    cards.push({
      id: t.id,
      rowNumber: t.rowNumber,
      title: t.name,
      columnId: (columns.find((c) => c.category === category) ?? columns[0])?.id ?? null,
      assignees: assigneesOf(t.resourceNames),
      parentId: stack.length ? stack[stack.length - 1].id : null,
      parentName: stack.length ? stack[stack.length - 1].name : null,
      ancestorIds: stack.map((s) => s.id),
      start: t.start,
      finish: t.finish,
      durationDays: t.durationDays,
      percentComplete: t.percentComplete,
      isMilestone: false,
      openImpacts: openImpacts(t.impacts).length,
      impactSeverity: topSeverity(openImpacts(t.impacts)),
      isPhase: true,
      taskCount: leaves.length,
      doneCount: leaves.filter((l) => l.percentComplete >= 100).length,
      lateCount: leaves.filter((l) => l.percentComplete < 100 && l.finish < today).length,
      riskCount: leaves.filter((l) => delayRisk({ start: l.start, finish: l.finish, percentComplete: l.percentComplete, isMilestone: l.isMilestone, isPhase: false }, today)).length,
    })
    stack.push(t)
  })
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

export interface DelayRisk {
  /** Quanto do prazo já passou (0–100) e quanto deveria estar pronto por isso. */
  expectedPercent: number
  /** Pontos percentuais abaixo do esperado. */
  gap: number
}

/** Folga aceita entre o esperado e o realizado antes de sinalizar risco (pontos percentuais). */
export const RISK_TOLERANCE = 20

const dayNumber = (iso: string) => Math.floor(Date.parse(`${iso.slice(0, 10)}T00:00:00Z`) / 86_400_000)

/**
 * Risco de atraso de uma tarefa em andamento no prazo: compara o % de evolução com o % do prazo (início → fim)
 * já consumido. Sem risco se concluída, marco, já atrasada (aí é atraso, não risco) ou ainda não iniciada.
 */
export function delayRisk(card: Pick<BoardCard, 'start' | 'finish' | 'percentComplete' | 'isMilestone' | 'isPhase'>, today: string): DelayRisk | null {
  if (card.isMilestone || card.isPhase || card.percentComplete >= 100 || card.finish < today || card.start > today) return null
  const total = dayNumber(card.finish) - dayNumber(card.start) + 1
  if (total <= 0) return null
  const elapsed = dayNumber(today) - dayNumber(card.start) + 1
  const expectedPercent = Math.min(100, Math.round((elapsed / total) * 100))
  const gap = expectedPercent - card.percentComplete
  return gap > RISK_TOLERANCE ? { expectedPercent, gap } : null
}
