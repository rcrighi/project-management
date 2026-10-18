import { describe, expect, it } from 'vitest'
import { buildPortfolio, type PortfolioEntry } from '@/domain/dashboard/PortfolioOverview'
import type { Analytics, ProjectHealth } from '@/domain/insights/ProjectAnalytics'
import type { Project } from '@/domain/projects/Project'

const project = (id: string, name: string): Project => ({ id, name, type: 'Web', version: '1', status: 'InProgress', groupId: null, groupName: null, createdAt: '2026-01-01' })

const analytics = (opts: Partial<Analytics> & { health: ProjectHealth; total: number; overdueCount?: number; actual: number; planned: number }): Analytics => {
  const { total, overdueCount = 0, actual, planned, ...over } = opts
  return {
  today: '2026-10-21', hasTasks: true, start: '2026-10-01', finish: '2026-11-30',
  plannedPercent: planned, actualPercent: actual, gap: planned - actual, spi: null, daysToFinish: 40, workdaysToFinish: 28,
  forecast: { finish: '2026-12-10', delayWorkdays: 0 },
  counts: { total, done: 0, onTrack: total - overdueCount, notStarted: 0, risk: 0, overdue: overdueCount, inProgress: total },
  insights: [], overdue: [], atRisk: [], upcoming: [], byAssignee: [], byPhase: [], byColumn: [],
  impactSummary: { open: 0, resolved: 0, delayDays: 0, byCategory: [], unexplainedOverdue: [] },
  plannedCurve: [], actualSeries: [], message: '', ...over,
  } as Analytics
}

describe('buildPortfolio', () => {
  it('pondera os percentuais pelo número de tarefas e ordena do mais crítico', () => {
    const entries: PortfolioEntry[] = [
      { project: project('a', 'Alfa'), analytics: analytics({ health: 'healthy', total: 10, actual: 50, planned: 50 }) },
      { project: project('b', 'Beta'), analytics: analytics({ health: 'late', total: 30, overdueCount: 5, actual: 10, planned: 70 }) },
    ]
    const o = buildPortfolio(entries, '2026-10-21')
    expect(o.projectCount).toBe(2)
    expect(o.actualPercent).toBeCloseTo((10 * 50 + 30 * 10) / 40)
    expect(o.plannedPercent).toBeCloseTo((10 * 50 + 30 * 70) / 40)
    expect(o.rows.map((r) => r.project.name)).toEqual(['Beta', 'Alfa'])
    expect(o.healthCounts).toMatchObject({ late: 1, healthy: 1 })
    expect(o.tasks).toMatchObject({ total: 40, overdue: 5 })
    expect(o.health).toBe('risk') // há projeto atrasado
  })

  it('marca como indisponíveis os projetos sem cronograma carregado', () => {
    const o = buildPortfolio([{ project: project('x', 'Sem dados'), analytics: null }], '2026-10-21')
    expect(o.unavailable.map((p) => p.name)).toEqual(['Sem dados'])
    expect(o.rows).toEqual([])
    expect(o.projectCount).toBe(1)
  })

  it('conta projetos com previsão de atraso e acha a próxima entrega', () => {
    const delayed = analytics({ health: 'attention', total: 5, actual: 40, planned: 45, finish: '2026-11-05', forecast: { finish: '2026-11-20', delayWorkdays: 11 } })
    const soon = analytics({ health: 'healthy', total: 5, actual: 60, planned: 60, finish: '2026-10-25' })
    const o = buildPortfolio([{ project: project('d', 'Atrasando'), analytics: delayed }, { project: project('s', 'Logo'), analytics: soon }], '2026-10-21')
    expect(o.forecastDelayed).toBe(1)
    expect(o.nextFinish).toEqual({ project: expect.objectContaining({ name: 'Logo' }), days: 4 })
  })
})
