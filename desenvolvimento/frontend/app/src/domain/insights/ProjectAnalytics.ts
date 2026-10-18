import { openImpacts, type ImpactCategory, type TaskImpact } from '../impacts/Impact'
import {
  addDays, addWorkdays, dateRange, diffDays, formatBR, workdaysBetween,
} from '../schedules/dates'
import type { BoardColumnDef, Schedule, ScheduleTask } from '../schedules/Schedule'
import type { ProgressPoint } from './ProgressPoint'

export type TaskHealth = 'done' | 'onTrack' | 'notStarted' | 'risk' | 'overdue'
export type ProjectHealth = 'empty' | 'done' | 'healthy' | 'attention' | 'risk' | 'late'

export const HEALTH_LABELS: Record<ProjectHealth, string> = {
  empty: 'Sem tarefas',
  done: 'Concluído',
  healthy: 'Saudável',
  attention: 'Atenção',
  risk: 'Em risco',
  late: 'Atrasado',
}

/** Pontos percentuais de atraso a partir dos quais cada nível é atingido. */
export const THRESHOLDS = { attentionGap: 5, riskGap: 15, taskBehind: 25, nearDeadlineDays: 3, nearDeadlineMaxPercent: 80, nearDeadlineBehind: 10 }

export interface TaskInsight {
  task: ScheduleTask
  health: TaskHealth
  /** % que deveria estar concluído no início de hoje, segundo o cronograma. */
  plannedPercent: number
  /** Dias corridos de atraso (só para tarefas atrasadas). */
  daysLate: number
  reasons: string[]
  assignees: string[]
  parentName: string | null
  columnName: string | null
  /** Todos os impactos registrados na atividade (abertos e resolvidos). */
  impacts: TaskImpact[]
}

export interface Forecast {
  /** Término previsto no ritmo atual (nulo quando ainda não há base para projetar). */
  finish: string | null
  /** Dias úteis de diferença para o término planejado (positivo = atraso). */
  delayWorkdays: number
}

export interface SeriesPoint {
  date: string
  value: number
}

export interface AssigneeLoad {
  name: string
  total: number
  done: number
  onTrack: number
  notStarted: number
  risk: number
  overdue: number
}

export interface PhaseProgress {
  id: string
  name: string
  total: number
  actual: number
  planned: number
  overdue: number
  risk: number
}

export interface ImpactCategorySummary {
  category: ImpactCategory
  /** Impactos abertos nesta categoria. */
  open: number
  /** Soma dos dias de atraso declarados nos impactos abertos. */
  delayDays: number
}

export interface ImpactSummary {
  open: number
  resolved: number
  /** Dias de atraso declarados nos impactos abertos. */
  delayDays: number
  byCategory: ImpactCategorySummary[]
  /** Tarefas atrasadas sem nenhum impacto registrado: o motivo do atraso ainda é desconhecido. */
  unexplainedOverdue: TaskInsight[]
}

export interface ColumnCount {
  column: BoardColumnDef
  count: number
}

export interface Analytics {
  today: string
  health: ProjectHealth
  hasTasks: boolean
  start: string | null
  finish: string | null
  plannedPercent: number
  actualPercent: number
  /** planejado − real, em pontos percentuais (positivo = atrás do plano). */
  gap: number
  /** Índice de desempenho de prazo (real ÷ planejado); nulo antes de haver planejado. */
  spi: number | null
  daysToFinish: number | null
  workdaysToFinish: number | null
  forecast: Forecast
  counts: Record<TaskHealth, number> & { total: number; inProgress: number }
  insights: TaskInsight[]
  overdue: TaskInsight[]
  atRisk: TaskInsight[]
  upcoming: TaskInsight[]
  byAssignee: AssigneeLoad[]
  byPhase: PhaseProgress[]
  byColumn: ColumnCount[]
  impactSummary: ImpactSummary
  plannedCurve: SeriesPoint[]
  actualSeries: SeriesPoint[]
  message: string
}

const leaves = (tasks: ScheduleTask[]) => tasks.filter((t) => !t.isSummary)
const clamp = (v: number, min = 0, max = 100) => Math.min(max, Math.max(min, v))

/** % esperado da tarefa no INÍCIO de `date` (dias úteis já decorridos ÷ duração). Marcos: 100 depois do dia. */
export function plannedPercentOfTask(t: ScheduleTask, date: string): number {
  if (t.isMilestone || t.durationDays === 0) return date > t.start ? 100 : 0
  if (date <= t.start) return 0
  if (date > t.finish) return 100
  const total = workdaysBetween(t.start, t.finish)
  return total === 0 ? 0 : clamp((workdaysBetween(t.start, addDays(date, -1)) / total) * 100)
}

/** Média ponderada pela duração (marcos pesam 0; se todos pesam 0, média simples). */
function weighted(tasks: ScheduleTask[], value: (t: ScheduleTask) => number): number {
  if (tasks.length === 0) return 0
  const weight = tasks.reduce((s, t) => s + t.durationDays, 0)
  if (weight === 0) return tasks.reduce((s, t) => s + value(t), 0) / tasks.length
  return tasks.reduce((s, t) => s + value(t) * t.durationDays, 0) / weight
}

export const plannedPercent = (tasks: ScheduleTask[], date: string): number => weighted(leaves(tasks), (t) => plannedPercentOfTask(t, date))
export const actualPercent = (tasks: ScheduleTask[]): number => weighted(leaves(tasks), (t) => t.percentComplete)

export const assigneesOf = (resourceNames: string): string[] =>
  (resourceNames ?? '').split(/[;,]/).map((n) => n.trim()).filter(Boolean)

/** Classifica cada tarefa-folha e explica o motivo do atraso/risco. */
function analyzeTasks(schedule: Schedule, today: string): TaskInsight[] {
  const byId = new Map(schedule.tasks.map((t) => [t.id, t]))
  const columns = new Map(schedule.columns.map((c) => [c.id, c.name]))
  const stack: ScheduleTask[] = []
  const result: TaskInsight[] = []

  const isOverdue = (t: ScheduleTask) => !t.isSummary && t.percentComplete < 100 && t.finish < today

  for (const t of schedule.tasks) {
    while (stack.length && stack[stack.length - 1].level >= t.level) stack.pop()
    if (t.isSummary) {
      stack.push(t)
      continue
    }

    const planned = Math.round(plannedPercentOfTask(t, today))
    const reasons: string[] = []
    let health: TaskHealth
    let daysLate = 0

    if (t.percentComplete >= 100) {
      health = 'done'
    } else if (t.finish < today) {
      health = 'overdue'
      daysLate = diffDays(today, t.finish)
      reasons.push(`Prazo venceu em ${formatBR(t.finish)} (${daysLate} ${daysLate === 1 ? 'dia' : 'dias'} de atraso)`)
    } else {
      if (t.start < today && t.percentComplete === 0 && !t.isMilestone) {
        reasons.push(`Não iniciada — estava prevista para ${formatBR(t.start)}`)
      } else if (t.start < today && planned - t.percentComplete >= THRESHOLDS.taskBehind) {
        reasons.push(`Ritmo abaixo do planejado: ${planned}% esperado, ${t.percentComplete}% realizado`)
      }
      const left = diffDays(t.finish, today)
      // Perto do prazo e abaixo do ritmo: o que falta provavelmente não cabe no tempo que resta.
      const behind = planned - t.percentComplete
      if (left <= THRESHOLDS.nearDeadlineDays && t.percentComplete < THRESHOLDS.nearDeadlineMaxPercent && behind >= THRESHOLDS.nearDeadlineBehind && !t.isMilestone && t.start < today && t.percentComplete > 0) {
        reasons.push(`Prazo próximo (${formatBR(t.finish)}) com só ${t.percentComplete}% concluído`)
      }
      for (const dep of t.predecessors) {
        const pred = byId.get(dep.taskId)
        if (pred && isOverdue(pred)) reasons.push(`Depende de #${pred.rowNumber} "${pred.name}", que está atrasada`)
      }
      health = reasons.length ? 'risk' : t.start >= today && t.percentComplete === 0 ? 'notStarted' : 'onTrack'
    }

    result.push({
      task: t,
      health,
      plannedPercent: planned,
      daysLate,
      reasons,
      assignees: assigneesOf(t.resourceNames),
      parentName: stack.length ? stack[stack.length - 1].name : null,
      columnName: t.columnId ? columns.get(t.columnId) ?? null : null,
      impacts: t.impacts ?? [],
    })
  }
  return result
}

function projectHealth(hasTasks: boolean, actual: number, planned: number, finish: string | null, today: string, counts: Analytics['counts']): ProjectHealth {
  if (!hasTasks) return 'empty'
  if (actual >= 99.5) return 'done'
  const gap = planned - actual
  const open = counts.total - counts.done
  if (finish && finish < today) return 'late'
  if (gap > THRESHOLDS.riskGap || counts.overdue >= 3 || (open > 0 && counts.overdue / open > 0.25)) return 'risk'
  if (gap > THRESHOLDS.attentionGap || counts.overdue > 0 || counts.risk > 0) return 'attention'
  return 'healthy'
}

/** Projeta o término mantendo o ritmo médio de avanço desde o início do projeto. */
function forecastFinish(start: string | null, finish: string | null, actual: number, today: string): Forecast {
  if (!start || !finish || actual >= 100) return { finish: actual >= 100 ? null : finish, delayWorkdays: 0 }
  const elapsed = workdaysBetween(start, addDays(today, -1))
  if (elapsed <= 0 || actual <= 0) return { finish: today > finish ? null : finish, delayWorkdays: 0 }
  const remaining = Math.min(3650, Math.ceil(((100 - actual) / actual) * elapsed))
  const projected = addWorkdays(today, remaining)
  const delay = projected > finish ? workdaysBetween(addDays(finish, 1), projected) : -workdaysBetween(addDays(projected, 1), finish)
  return { finish: projected, delayWorkdays: delay }
}

function summarize(insights: TaskInsight[]): Analytics['counts'] {
  const c = { done: 0, onTrack: 0, notStarted: 0, risk: 0, overdue: 0 }
  for (const i of insights) c[i.health]++
  return { ...c, total: insights.length, inProgress: c.onTrack + c.risk }
}

function buildMessage(health: ProjectHealth, gap: number, counts: Analytics['counts'], forecast: Forecast): string {
  const late = counts.overdue === 1 ? '1 tarefa atrasada' : `${counts.overdue} tarefas atrasadas`
  const risk = counts.risk === 1 ? '1 tarefa em risco' : `${counts.risk} tarefas em risco`
  const pts = Math.round(Math.abs(gap))
  switch (health) {
    case 'empty': return 'Ainda não há tarefas no cronograma deste projeto.'
    case 'done': return 'Todas as tarefas foram concluídas. Projeto entregue!'
    case 'late': return `O prazo do projeto venceu e ainda há trabalho em aberto. ${late}.`
    case 'risk': return `O projeto está ${pts} pontos abaixo do planejado, com ${late} e ${risk}. ${forecast.delayWorkdays > 0 ? `No ritmo atual, termina ${forecast.delayWorkdays} dias úteis depois do previsto.` : 'Ação imediata recomendada.'}`
    case 'attention': return `O projeto está próximo do plano, mas pede atenção: ${late} e ${risk}.`
    default: return gap < -2 ? `O projeto está ${pts} pontos à frente do planejado. Nenhuma tarefa atrasada.` : 'O projeto está caminhando conforme o planejado. Nenhuma tarefa atrasada ou em risco.'
  }
}

function loadByAssignee(insights: TaskInsight[]): AssigneeLoad[] {
  const map = new Map<string, AssigneeLoad>()
  for (const i of insights) {
    for (const name of i.assignees.length ? i.assignees : ['Sem responsável']) {
      const row = map.get(name) ?? { name, total: 0, done: 0, onTrack: 0, notStarted: 0, risk: 0, overdue: 0 }
      row.total++
      row[i.health]++
      map.set(name, row)
    }
  }
  return [...map.values()].sort((a, b) => (a.name === 'Sem responsável' ? 1 : b.name === 'Sem responsável' ? -1 : b.total - a.total || a.name.localeCompare(b.name, 'pt-BR')))
}

/** Uma linha por fase (resumo de nível 0); tarefas soltas no nível 0 formam "Sem fase". */
function progressByPhase(schedule: Schedule, insights: TaskInsight[], today: string): PhaseProgress[] {
  const phases: PhaseProgress[] = []
  const tasks = schedule.tasks
  let current: { phase: ScheduleTask; list: TaskInsight[] } | null = null
  const loose: TaskInsight[] = []
  const flush = () => {
    if (!current) return
    const list = current.list.map((i) => i.task)
    phases.push({
      id: current.phase.id, name: current.phase.name, total: list.length, actual: Math.round(weighted(list, (t) => t.percentComplete)),
      planned: Math.round(weighted(list, (t) => plannedPercentOfTask(t, today))),
      overdue: current.list.filter((i) => i.health === 'overdue').length, risk: current.list.filter((i) => i.health === 'risk').length,
    })
    current = null
  }
  const byTask = new Map(insights.map((i) => [i.task.id, i]))
  for (const t of tasks) {
    if (t.level === 0) {
      flush()
      if (t.isSummary) current = { phase: t, list: [] }
      else if (byTask.has(t.id)) loose.push(byTask.get(t.id)!)
    } else if (current && byTask.has(t.id)) {
      current.list.push(byTask.get(t.id)!)
    }
  }
  flush()
  if (loose.length) {
    const list = loose.map((i) => i.task)
    phases.push({
      id: 'loose', name: phases.length ? 'Sem fase' : 'Tarefas', total: list.length, actual: Math.round(weighted(list, (t) => t.percentComplete)),
      planned: Math.round(weighted(list, (t) => plannedPercentOfTask(t, today))),
      overdue: loose.filter((i) => i.health === 'overdue').length, risk: loose.filter((i) => i.health === 'risk').length,
    })
  }
  return phases.filter((p) => p.total > 0)
}

function summarizeImpacts(insights: TaskInsight[]): ImpactSummary {
  const all = insights.flatMap((i) => i.impacts)
  const open = openImpacts(all)
  const byCategory = new Map<ImpactCategory, ImpactCategorySummary>()
  for (const i of open) {
    const row = byCategory.get(i.category) ?? { category: i.category, open: 0, delayDays: 0 }
    row.open++
    row.delayDays += i.delayDays
    byCategory.set(i.category, row)
  }
  return {
    open: open.length,
    resolved: all.length - open.length,
    delayDays: open.reduce((sum, i) => sum + i.delayDays, 0),
    byCategory: [...byCategory.values()].sort((a, b) => b.open - a.open || b.delayDays - a.delayDays),
    unexplainedOverdue: insights.filter((i) => i.health === 'overdue' && i.impacts.length === 0),
  }
}

/** Curva planejada (um ponto por dia, do início ao fim + 1 dia, quando chega a 100%). */
export function buildPlannedCurve(tasks: ScheduleTask[], start: string, finish: string): SeriesPoint[] {
  return dateRange(start, addDays(finish, 1)).map((date) => ({ date, value: Math.round(plannedPercent(tasks, date) * 10) / 10 }))
}

/** Série real: histórico gravado + o valor de hoje (calculado agora). */
export function buildActualSeries(history: ProgressPoint[], today: string, actualToday: number): SeriesPoint[] {
  const byDate = new Map(history.filter((h) => h.date < today).map((h) => [h.date, h.percentComplete]))
  const series = [...byDate].map(([date, value]) => ({ date, value })).sort((a, b) => a.date.localeCompare(b.date))
  series.push({ date: today, value: Math.round(actualToday * 10) / 10 })
  return series
}

export function analyze(schedule: Schedule, history: ProgressPoint[], today: string): Analytics {
  const insights = analyzeTasks(schedule, today)
  const tasks = leaves(schedule.tasks)
  const hasTasks = tasks.length > 0
  const start = hasTasks ? tasks.reduce((a, t) => (t.start < a ? t.start : a), tasks[0].start) : null
  const finish = hasTasks ? tasks.reduce((a, t) => (t.finish > a ? t.finish : a), tasks[0].finish) : null

  const planned = hasTasks ? plannedPercent(tasks, today) : 0
  const actual = hasTasks ? actualPercent(tasks) : 0
  const counts = summarize(insights)
  const forecast = forecastFinish(start, finish, actual, today)
  const health = projectHealth(hasTasks, actual, planned, finish, today, counts)
  const gap = planned - actual

  const open = (list: TaskInsight[]) => list.filter((i) => i.health !== 'done')
  const upcoming = open(insights)
    .filter((i) => i.health !== 'overdue' && i.task.finish >= today && diffDays(i.task.finish, today) <= 14)
    .sort((a, b) => a.task.finish.localeCompare(b.task.finish) || a.task.rowNumber - b.task.rowNumber)

  const colCounts = schedule.columns.map((column) => ({ column, count: insights.filter((i) => i.task.columnId === column.id).length }))

  return {
    today,
    health,
    hasTasks,
    start,
    finish,
    plannedPercent: planned,
    actualPercent: actual,
    gap,
    spi: planned > 0 ? Math.round((actual / planned) * 100) / 100 : null,
    daysToFinish: finish ? diffDays(finish, today) : null,
    workdaysToFinish: finish && finish >= today ? workdaysBetween(today, finish) : finish ? 0 : null,
    forecast,
    counts,
    insights,
    overdue: insights.filter((i) => i.health === 'overdue').sort((a, b) => b.daysLate - a.daysLate || a.task.rowNumber - b.task.rowNumber),
    atRisk: insights.filter((i) => i.health === 'risk').sort((a, b) => b.reasons.length - a.reasons.length || a.task.finish.localeCompare(b.task.finish)),
    upcoming,
    byAssignee: loadByAssignee(insights),
    byPhase: progressByPhase(schedule, insights, today),
    byColumn: colCounts,
    impactSummary: summarizeImpacts(insights),
    plannedCurve: hasTasks && start && finish ? buildPlannedCurve(tasks, start, finish) : [],
    actualSeries: hasTasks ? buildActualSeries(history, today, actual) : [],
    message: buildMessage(health, gap, counts, forecast),
  }
}
