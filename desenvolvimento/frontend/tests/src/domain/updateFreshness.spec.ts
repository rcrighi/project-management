import { describe, expect, it } from 'vitest'
import type { AuditAction, AuditEntry } from '@/domain/audit/Audit'
import { analyzeUpdates, freshnessOf, FRESHNESS_LIMITS } from '@/domain/audit/UpdateFreshness'
import { analyze } from '@/domain/insights/ProjectAnalytics'
import type { Schedule, ScheduleTask } from '@/domain/schedules/Schedule'
import { workdaysBetween } from '@/domain/schedules/dates'

// Hoje: quarta-feira 21/10/2026.
const TODAY = '2026-10-21'

let n = 0
const task = (over: Partial<ScheduleTask> & { start: string; finish: string }): ScheduleTask => {
  n++
  return {
    id: `t${n}`, rowNumber: n, wbs: String(n), level: 1, name: `Tarefa ${n}`, durationDays: workdaysBetween(over.start, over.finish),
    percentComplete: 0, resourceNames: '', notes: '', isSummary: false, isMilestone: false, status: 'New', columnId: null, predecessors: [], impacts: [],
    baselineStart: null, baselineFinish: null, slackDays: 0, isCritical: false, ...over,
  }
}
const entry = (t: ScheduleTask, at: string, action: AuditAction = 'Updated', changedBy = 'Ana'): AuditEntry =>
  ({ id: `${t.id}-${at}`, taskId: t.id, taskName: t.name, action, changedBy, at, changes: [] })

function scenario() {
  n = 0
  const running = task({ name: 'Em andamento', start: '2026-10-19', finish: '2026-10-23', percentComplete: 40 })
  const late = task({ name: 'Atrasada', start: '2026-10-12', finish: '2026-10-16', percentComplete: 50 })
  const never = task({ name: 'Sem registro', start: '2026-10-12', finish: '2026-10-14', percentComplete: 10 })
  const notStarted = task({ name: 'Futura', start: '2026-10-26', finish: '2026-10-30' })
  const done = task({ name: 'Pronta', start: '2026-10-12', finish: '2026-10-16', percentComplete: 100 })
  const tasks = [running, late, never, notStarted, done]
  const schedule: Schedule = { projectId: 'p', projectName: 'P', start: null, finish: null, percentComplete: 0, tasks, columns: [], hasBaseline: false }
  return { running, late, never, notStarted, done, insights: analyze(schedule, [], TODAY).insights }
}

describe('freshnessOf', () => {
  it('classifica pelos limites de dias sem atualização', () => {
    expect(freshnessOf(0)).toBe('fresh')
    expect(freshnessOf(FRESHNESS_LIMITS.stale - 1)).toBe('fresh')
    expect(freshnessOf(FRESHNESS_LIMITS.stale)).toBe('stale')
    expect(freshnessOf(FRESHNESS_LIMITS.critical)).toBe('critical')
    expect(freshnessOf(null)).toBe('unknown')
  })
})

describe('analyzeUpdates', () => {
  it('monitora só atividades em execução ou atrasadas, da mais parada para a mais recente', () => {
    const s = scenario()
    const history = [entry(s.running, '2026-10-20T10:00:00'), entry(s.late, '2026-10-12T09:00:00')]
    const u = analyzeUpdates(s.insights, history, TODAY)

    expect(u.monitored.map((m) => m.insight.task.name)).toEqual(['Sem registro', 'Atrasada', 'Em andamento'])
    expect(u.inProgress).toBe(1)
    expect(u.overdue).toBe(2)
    const byName = Object.fromEntries(u.monitored.map((m) => [m.insight.task.name, m]))
    expect(byName['Em andamento'].daysSince).toBe(1)
    expect(byName['Em andamento'].freshness).toBe('fresh')
    expect(byName['Atrasada'].daysSince).toBe(9)
    expect(byName['Atrasada'].freshness).toBe('critical')
    expect(byName['Sem registro'].last).toBeNull()
    expect(byName['Sem registro'].freshness).toBe('unknown')
    expect(u.stale.map((m) => m.insight.task.name)).toEqual(['Sem registro', 'Atrasada'])
  })

  it('a última atualização do projeto ignora recálculos automáticos', () => {
    const s = scenario()
    const history = [
      entry(s.running, '2026-10-21T08:00:00', 'Recalculated', 'sistema'),
      entry(s.running, '2026-10-18T15:30:00', 'StatusChanged', 'Bruno'),
      entry(s.late, '2026-10-10T09:00:00'),
    ]
    const u = analyzeUpdates(s.insights, history, TODAY)

    expect(u.last?.changedBy).toBe('Bruno')
    expect(u.daysSince).toBe(3)
    expect(u.freshness).toBe('stale')
    expect(u.recent.map((e) => e.action)).toEqual(['StatusChanged', 'Updated'])
  })

  it('sem nenhum histórico não há última atualização', () => {
    const u = analyzeUpdates(scenario().insights, [], TODAY)
    expect(u.last).toBeNull()
    expect(u.daysSince).toBeNull()
    expect(u.freshness).toBe('unknown')
  })
})
