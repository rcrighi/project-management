import { describe, expect, it } from 'vitest'
import { analyzeLeveling, reassignNames } from '@/domain/resources/ResourceLeveling'
import type { Resource } from '@/domain/resources/Resource'
import type { ScheduleTask } from '@/domain/schedules/Schedule'

const task = (id: string, over: Partial<ScheduleTask>): ScheduleTask => ({
  id, rowNumber: Number(id), wbs: id, level: 1, name: `T${id}`, durationDays: 5, start: '2026-03-02', finish: '2026-03-06', percentComplete: 0,
  resourceNames: '', notes: '', isSummary: false, isMilestone: false, status: 'New', columnId: null, predecessors: [], impacts: [],
  baselineStart: null, baselineFinish: null, slackDays: 0, isCritical: false, ...over,
})
const res = (name: string, role = 'Dev', hourlyRate = 100): Resource => ({ id: name, name, role, hourlyRate })

describe('analyzeLeveling', () => {
  it('não detecta sobrecarga com uma tarefa por vez', () => {
    const r = analyzeLeveling([task('1', { resourceNames: 'Ana' }), task('2', { resourceNames: 'Ana', start: '2026-03-09', finish: '2026-03-13' })], [res('Ana')])
    expect(r.overloaded).toEqual([])
    expect(r.suggestions).toEqual([])
    expect(r.peak).toBe(100)
  })

  it('detecta tarefas simultâneas e sugere o recurso livre da mesma função', () => {
    const tasks = [task('1', { resourceNames: 'Ana', isCritical: true }), task('2', { resourceNames: 'Ana', slackDays: 4 })]
    const r = analyzeLeveling(tasks, [res('Ana'), res('Bia', 'QA'), res('Caio', 'Dev', 120)])
    expect(r.overloaded.map((p) => p.name)).toEqual(['Ana'])
    expect(r.peak).toBe(200)
    expect(r.totalOverDays).toBe(5)
    expect(r.tasksInConflict).toBe(2)
    expect(r.suggestions).toHaveLength(1)
    // move a tarefa não crítica, para quem tem a mesma função
    expect(r.suggestions[0]).toMatchObject({ taskId: '2', from: 'Ana', to: 'Caio', sameRole: true, relievedDays: 5, costDelta: 5 * 8 * 20 })
    expect(r.projected.every((p) => !p.isOverloaded)).toBe(true)
    expect(r.unresolved).toEqual([])
  })

  it('não escolhe quem já está ocupado no período', () => {
    const tasks = [task('1', { resourceNames: 'Ana' }), task('2', { resourceNames: 'Ana' }), task('3', { resourceNames: 'Bia' })]
    const r = analyzeLeveling(tasks, [res('Ana'), res('Bia'), res('Caio')])
    expect(r.suggestions[0].to).toBe('Caio')
  })

  it('informa quando não há ninguém livre', () => {
    const r = analyzeLeveling([task('1', { resourceNames: 'Ana' }), task('2', { resourceNames: 'Ana' })], [res('Ana')])
    expect(r.suggestions).toEqual([])
    expect(r.unresolved).toMatchObject([{ name: 'Ana', remainingDays: 5 }])
  })

  it('ignora resumos, marcos e tarefas concluídas', () => {
    const tasks = [task('1', { resourceNames: 'Ana' }), task('2', { resourceNames: 'Ana', percentComplete: 100 }), task('3', { resourceNames: 'Ana', isMilestone: true, durationDays: 0 })]
    expect(analyzeLeveling(tasks, [res('Ana')]).overloaded).toEqual([])
  })

  it('resolve duas sobrecargas em sequência', () => {
    const tasks = ['1', '2', '3'].map((id) => task(id, { resourceNames: 'Ana' }))
    const r = analyzeLeveling(tasks, [res('Ana'), res('Bia'), res('Caio')])
    expect(r.suggestions.map((s) => s.to).sort()).toEqual(['Bia', 'Caio'])
    expect(r.projected.every((p) => !p.isOverloaded)).toBe(true)
  })
})

describe('reassignNames', () => {
  it('troca o nome sem repetir', () => {
    expect(reassignNames(['Ana', 'Bia'], 'ana', 'Caio')).toEqual(['Caio', 'Bia'])
    expect(reassignNames(['Ana', 'Bia'], 'ana', 'bia')).toEqual(['bia'])
  })
})
