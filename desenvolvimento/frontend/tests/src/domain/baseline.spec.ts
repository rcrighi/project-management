import { describe, expect, it } from 'vitest'
import { finishVariance, formatVariance, hasBaseline, startVariance, summarize, workdaysBetween } from '@/domain/schedules/Baseline'
import { baselineGeometry, buildTimeline } from '@/domain/schedules/GanttLayout'
import type { Schedule, ScheduleTask } from '@/domain/schedules/Schedule'

const task = (n: number, over: Partial<ScheduleTask> = {}): ScheduleTask => ({
  id: `t${n}`, rowNumber: n, wbs: String(n), level: 0, name: `T${n}`, durationDays: 2,
  start: '2026-10-19', finish: '2026-10-20', percentComplete: 0, resourceNames: '', notes: '',
  isSummary: false, isMilestone: false, status: 'New', columnId: null, predecessors: [], impacts: [],
  baselineStart: null, baselineFinish: null, slackDays: 0, isCritical: false, ...over,
})

describe('workdaysBetween', () => {
  it('conta só dias úteis, com sinal', () => {
    expect(workdaysBetween('2026-10-19', '2026-10-19')).toBe(0)
    expect(workdaysBetween('2026-10-19', '2026-10-23')).toBe(4)
    expect(workdaysBetween('2026-10-23', '2026-10-26')).toBe(1) // sexta -> segunda
    expect(workdaysBetween('2026-10-19', '2026-10-27')).toBe(6)
    expect(workdaysBetween('2026-10-27', '2026-10-19')).toBe(-6)
  })
})

describe('variação da baseline', () => {
  it('é nula sem baseline e positiva quando atrasa', () => {
    expect(hasBaseline(task(1))).toBe(false)
    expect(finishVariance(task(1))).toBeNull()
    const late = task(2, { start: '2026-10-21', finish: '2026-10-22', baselineStart: '2026-10-19', baselineFinish: '2026-10-20' })
    expect(startVariance(late)).toBe(2)
    expect(finishVariance(late)).toBe(2)
    expect(finishVariance(task(3, { baselineStart: '2026-10-19', baselineFinish: '2026-10-21' }))).toBe(-1)
  })
  it('formata a variação', () => {
    expect([formatVariance(null), formatVariance(0), formatVariance(3), formatVariance(-2)]).toEqual(['—', 'no prazo', '+3 d', '−2 d'])
  })
  it('resume término do projeto, tarefas atrasadas e críticas', () => {
    const tasks = [
      task(1, { isCritical: true, baselineStart: '2026-10-19', baselineFinish: '2026-10-20' }),
      task(2, { start: '2026-10-21', finish: '2026-10-23', isCritical: true, baselineStart: '2026-10-21', baselineFinish: '2026-10-21' }),
      task(3, { isSummary: true, isCritical: true }),
    ]
    const schedule = { projectId: 'p', projectName: 'P', start: '2026-10-19', finish: '2026-10-23', percentComplete: 0, tasks, columns: [], hasBaseline: true } as Schedule
    expect(summarize(schedule)).toEqual({ finishVariance: 2, lateTasks: 1, criticalTasks: 2 })
    expect(summarize({ ...schedule, hasBaseline: false }).finishVariance).toBeNull()
  })
})

describe('baseline no Gantt', () => {
  it('posiciona a barra da baseline e inclui as datas dela na linha do tempo', () => {
    const t = task(1, { start: '2026-10-26', finish: '2026-10-27', baselineStart: '2026-10-19', baselineFinish: '2026-10-21' })
    const tl = buildTimeline([t], 'day', '2026-10-26')
    const g = baselineGeometry(t, 2, tl)!
    expect(g.width).toBe(3 * tl.pixelsPerDay)
    expect(g.y).toBe(72)
    expect(baselineGeometry(task(2), 0, tl)).toBeNull()
    // sem a baseline, a linha do tempo começaria depois dela
    const early = task(3, { start: '2026-10-26', finish: '2026-10-27', baselineStart: '2026-09-01', baselineFinish: '2026-09-02' })
    expect(buildTimeline([early], 'day', '2026-10-26').start < '2026-09-02').toBe(true)
  })
})
