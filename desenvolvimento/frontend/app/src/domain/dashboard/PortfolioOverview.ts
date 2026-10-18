import type { Project } from '../projects/Project'
import { diffDays } from '../schedules/dates'
import type { ImpactCategory } from '../impacts/Impact'
import type { Analytics, ProjectHealth, TaskInsight } from '../insights/ProjectAnalytics'

/** Um projeto do portfólio com a sua análise (nula quando o cronograma não pôde ser carregado). */
export interface PortfolioEntry {
  project: Project
  analytics: Analytics | null
}

export interface PortfolioRow {
  project: Project
  analytics: Analytics
  /** Ordem de gravidade (maior = mais crítico), usada para ordenar a lista. */
  severity: number
}

export interface PortfolioTaskRef {
  projectId: string
  projectName: string
  insight: TaskInsight
}

export interface PortfolioAssignee {
  name: string
  total: number
  open: number
  overdue: number
  risk: number
}

export interface PortfolioImpactCategory {
  category: ImpactCategory
  open: number
  delayDays: number
}

export interface PortfolioOverview {
  today: string
  projectCount: number
  /** Projetos cujo cronograma falhou ao carregar. */
  unavailable: Project[]
  rows: PortfolioRow[]
  healthCounts: Record<ProjectHealth, number>
  /** Médias ponderadas pelo número de tarefas de cada projeto. */
  actualPercent: number
  plannedPercent: number
  gap: number
  health: ProjectHealth
  tasks: { total: number; done: number; inProgress: number; notStarted: number; risk: number; overdue: number }
  impacts: { open: number; delayDays: number; unexplainedOverdue: number; byCategory: PortfolioImpactCategory[] }
  /** Projetos cuja previsão de término ultrapassa o prazo. */
  forecastDelayed: number
  nextFinish: { project: Project; days: number } | null
  overdueTasks: PortfolioTaskRef[]
  upcomingTasks: PortfolioTaskRef[]
  assignees: PortfolioAssignee[]
}

const SEVERITY: Record<ProjectHealth, number> = { late: 5, risk: 4, attention: 3, healthy: 2, empty: 1, done: 0 }

export const emptyPortfolio = (today = ''): PortfolioOverview => ({
  today, projectCount: 0, unavailable: [], rows: [],
  healthCounts: { empty: 0, done: 0, healthy: 0, attention: 0, risk: 0, late: 0 },
  actualPercent: 0, plannedPercent: 0, gap: 0, health: 'empty',
  tasks: { total: 0, done: 0, inProgress: 0, notStarted: 0, risk: 0, overdue: 0 },
  impacts: { open: 0, delayDays: 0, unexplainedOverdue: 0, byCategory: [] },
  forecastDelayed: 0, nextFinish: null, overdueTasks: [], upcomingTasks: [], assignees: [],
})

/** Saúde do portfólio como um todo, a partir da distribuição dos projetos e do desvio médio. */
function portfolioHealth(counts: Record<ProjectHealth, number>, active: number, gap: number): ProjectHealth {
  if (active === 0) return counts.done > 0 ? 'done' : 'empty'
  if (counts.late > 0 || counts.risk / active > 0.25) return 'risk'
  if (counts.risk > 0 || counts.attention / active > 0.4 || gap > 5) return 'attention'
  return 'healthy'
}

export function buildPortfolio(entries: PortfolioEntry[], today: string): PortfolioOverview {
  const out = emptyPortfolio(today)
  out.projectCount = entries.length

  const categories = new Map<ImpactCategory, PortfolioImpactCategory>()
  const people = new Map<string, PortfolioAssignee>()
  let weight = 0
  let actualSum = 0
  let plannedSum = 0

  for (const { project, analytics: a } of entries) {
    if (!a) { out.unavailable.push(project); continue }
    out.rows.push({ project, analytics: a, severity: SEVERITY[a.health] })
    out.healthCounts[a.health]++

    const w = a.counts.total
    weight += w
    actualSum += a.actualPercent * w
    plannedSum += a.plannedPercent * w

    out.tasks.total += a.counts.total
    out.tasks.done += a.counts.done
    out.tasks.inProgress += a.counts.onTrack
    out.tasks.notStarted += a.counts.notStarted
    out.tasks.risk += a.counts.risk
    out.tasks.overdue += a.counts.overdue

    out.impacts.open += a.impactSummary.open
    out.impacts.delayDays += a.impactSummary.delayDays
    out.impacts.unexplainedOverdue += a.impactSummary.unexplainedOverdue.length
    for (const c of a.impactSummary.byCategory) {
      const row = categories.get(c.category) ?? { category: c.category, open: 0, delayDays: 0 }
      row.open += c.open
      row.delayDays += c.delayDays
      categories.set(c.category, row)
    }

    if (a.forecast.delayWorkdays > 0) out.forecastDelayed++
    if (a.finish && a.health !== 'done' && a.finish >= today) {
      const days = diffDays(a.finish, today)
      if (!out.nextFinish || days < out.nextFinish.days) out.nextFinish = { project, days }
    }

    const ref = (insight: TaskInsight): PortfolioTaskRef => ({ projectId: project.id, projectName: project.name, insight })
    out.overdueTasks.push(...a.overdue.map(ref))
    out.upcomingTasks.push(...a.upcoming.map(ref))

    for (const i of a.insights) {
      if (i.health === 'done') continue
      for (const name of i.assignees) {
        const p = people.get(name) ?? { name, total: 0, open: 0, overdue: 0, risk: 0 }
        p.total++
        p.open++
        if (i.health === 'overdue') p.overdue++
        if (i.health === 'risk') p.risk++
        people.set(name, p)
      }
    }
  }

  out.actualPercent = weight ? actualSum / weight : 0
  out.plannedPercent = weight ? plannedSum / weight : 0
  out.gap = out.plannedPercent - out.actualPercent
  const active = out.rows.filter((r) => r.analytics.health !== 'done' && r.analytics.health !== 'empty').length
  out.health = portfolioHealth(out.healthCounts, active, out.gap)

  out.rows.sort((x, y) => y.severity - x.severity || y.analytics.gap - x.analytics.gap || x.project.name.localeCompare(y.project.name, 'pt-BR'))
  out.overdueTasks.sort((x, y) => y.insight.daysLate - x.insight.daysLate)
  out.upcomingTasks.sort((x, y) => x.insight.task.finish.localeCompare(y.insight.task.finish))
  out.impacts.byCategory = [...categories.values()].sort((x, y) => y.open - x.open || y.delayDays - x.delayDays)
  out.assignees = [...people.values()].sort((x, y) => y.overdue - x.overdue || y.open - x.open || x.name.localeCompare(y.name, 'pt-BR'))
  return out
}
