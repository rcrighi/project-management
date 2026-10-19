import { finishVariance } from './Baseline'
import type { ScheduleTask } from './Schedule'
import { L } from '../shared/Localization'

/** Fase = tarefa-resumo de nível 0 (ou o grupo das tarefas soltas, sem fase). */
export interface CriticalPhase {
  id: string
  wbs: string
  name: string
  /** Tarefas (não resumo) da fase, na ordem do cronograma. */
  tasks: ScheduleTask[]
  /** Tarefas críticas da fase, em ordem de execução (início, depois término). */
  critical: ScheduleTask[]
  start: string
  finish: string
  percentComplete: number
  /** Menor folga entre as tarefas da fase (0 = a fase está no caminho crítico). */
  minSlack: number
  isCritical: boolean
  /** Dias úteis de trabalho concatenados no caminho crítico da fase (soma das durações das críticas). */
  criticalDays: number
  /** Críticas já atrasadas em relação à baseline. */
  lateCritical: number
  /** Críticas com impacto em aberto. */
  atRisk: number
}

export const UNPHASED_ID = '__sem-fase__'

const byExecution = (a: ScheduleTask, b: ScheduleTask) => a.start.localeCompare(b.start) || a.finish.localeCompare(b.finish) || a.rowNumber - b.rowNumber

function describe(id: string, wbs: string, name: string, tasks: ScheduleTask[]): CriticalPhase {
  const critical = tasks.filter((t) => t.isCritical).sort(byExecution)
  const weight = tasks.reduce((s, t) => s + t.durationDays, 0)
  const percent = tasks.length === 0 ? 0
    : weight === 0 ? Math.round(tasks.reduce((s, t) => s + t.percentComplete, 0) / tasks.length)
      : Math.round(tasks.reduce((s, t) => s + t.durationDays * t.percentComplete, 0) / weight)
  return {
    id, wbs, name, tasks, critical,
    start: tasks.reduce((m, t) => (t.start < m ? t.start : m), tasks[0].start),
    finish: tasks.reduce((m, t) => (t.finish > m ? t.finish : m), tasks[0].finish),
    percentComplete: percent,
    minSlack: Math.min(...tasks.map((t) => t.slackDays ?? 0)),
    isCritical: critical.length > 0,
    criticalDays: critical.reduce((s, t) => s + t.durationDays, 0),
    lateCritical: critical.filter((t) => (finishVariance(t) ?? 0) > 0).length,
    atRisk: critical.filter((t) => (t.impacts ?? []).some((i) => !i.resolved)).length,
  }
}

/** Agrupa o cronograma em fases (resumos de nível 0) e calcula o caminho crítico de cada uma. */
export function buildCriticalPhases(all: ScheduleTask[]): CriticalPhase[] {
  const phases: CriticalPhase[] = []
  const loose: ScheduleTask[] = []
  for (let i = 0; i < all.length; i++) {
    const t = all[i]
    if (t.level !== 0) continue
    if (!t.isSummary) { loose.push(t); continue }
    let end = i
    while (end + 1 < all.length && all[end + 1].level > 0) end++
    const leaves = all.slice(i + 1, end + 1).filter((x) => !x.isSummary)
    if (leaves.length) phases.push(describe(t.id, t.wbs, t.name, leaves))
    i = end
  }
  if (loose.length) phases.push(describe(UNPHASED_ID, '', L('Tarefas sem fase'), loose))
  return phases
}

export interface CriticalOverview {
  phases: number
  criticalPhases: number
  tasks: number
  criticalTasks: number
  /** Término do projeto (fim da última tarefa crítica). */
  finish: string | null
}

export function overviewOf(phases: CriticalPhase[]): CriticalOverview {
  const critical = phases.flatMap((p) => p.critical)
  return {
    phases: phases.length,
    criticalPhases: phases.filter((p) => p.isCritical).length,
    tasks: phases.reduce((s, p) => s + p.tasks.length, 0),
    criticalTasks: critical.length,
    finish: critical.reduce<string | null>((m, t) => (m === null || t.finish > m ? t.finish : m), null),
  }
}
