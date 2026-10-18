import { mount } from '@vue/test-utils'
import { describe, expect, it } from 'vitest'
import { buildCriticalPhases, overviewOf } from '@/domain/schedules/CriticalPhases'
import type { Schedule, ScheduleTask } from '@/domain/schedules/Schedule'
import CriticalPathDialog from '@/presentation/components/CriticalPathDialog.vue'

const mk = (n: number, over: Partial<ScheduleTask> = {}): ScheduleTask => ({
  id: `t${n}`, rowNumber: n, wbs: String(n), level: 1, name: `Tarefa ${n}`, durationDays: 2,
  start: '2026-10-19', finish: '2026-10-20', percentComplete: 0, resourceNames: '', notes: '',
  isSummary: false, isMilestone: false, status: 'New', columnId: null, predecessors: [], impacts: [],
  baselineStart: null, baselineFinish: null, slackDays: 5, isCritical: false, ...over,
})
// Fase 1 (crítica): t2 crítica, t3 com folga. Fase 2 (folga 4): t5. Tarefa solta: t6.
const tasks: ScheduleTask[] = [
  mk(1, { level: 0, isSummary: true, name: 'Fase A', isCritical: true }),
  mk(2, { isCritical: true, slackDays: 0, start: '2026-10-21', finish: '2026-10-22', percentComplete: 100 }),
  mk(3, { slackDays: 3 }),
  mk(4, { level: 0, isSummary: true, name: 'Fase B' }),
  mk(5, { slackDays: 4 }),
  mk(6, { level: 0, slackDays: 7 }),
]
const schedule = (over: Partial<Schedule> = {}): Schedule =>
  ({ projectId: 'p', projectName: 'Portal', start: '2026-10-19', finish: '2026-10-22', percentComplete: 0, tasks, columns: [], hasBaseline: false, ...over })

describe('buildCriticalPhases', () => {
  const phases = buildCriticalPhases(tasks)
  it('agrupa por fase e coloca as tarefas soltas num grupo próprio', () => {
    expect(phases.map((p) => p.name)).toEqual(['Fase A', 'Fase B', 'Tarefas sem fase'])
    expect(phases.map((p) => p.tasks.length)).toEqual([2, 1, 1])
  })
  it('calcula criticidade, folga mínima e andamento de cada fase', () => {
    const [a, b] = phases
    expect(a.isCritical).toBe(true)
    expect(a.critical.map((t) => t.id)).toEqual(['t2'])
    expect(a.minSlack).toBe(0)
    expect(a.criticalDays).toBe(2)
    expect(a.percentComplete).toBe(50)
    expect(b.isCritical).toBe(false)
    expect(b.minSlack).toBe(4)
  })
  it('resume o projeto', () => {
    expect(overviewOf(phases)).toEqual({ phases: 3, criticalPhases: 1, tasks: 4, criticalTasks: 1, finish: '2026-10-22' })
  })
  it('ordena as críticas pela execução e conta atrasadas e com impacto', () => {
    const t = [
      mk(1, { level: 0, isSummary: true }),
      mk(2, { isCritical: true, start: '2026-10-26', finish: '2026-10-27', baselineStart: '2026-10-21', baselineFinish: '2026-10-22' }),
      mk(3, { isCritical: true, impacts: [{ resolved: false }] as ScheduleTask['impacts'] }),
    ]
    const [p] = buildCriticalPhases(t)
    expect(p.critical.map((x) => x.id)).toEqual(['t3', 't2'])
    expect(p.lateCritical).toBe(1)
    expect(p.atRisk).toBe(1)
  })
})

describe('CriticalPathDialog', () => {
  const mountIt = (extra: object = {}) =>
    mount(CriticalPathDialog, { props: { open: true, schedule: schedule(), highlighted: false, ...extra }, attachTo: document.body })
  const q = (sel: string) => Array.from(document.body.querySelectorAll<HTMLElement>(sel))

  it('mostra um bloco por fase com o selo de crítica ou folga e os indicadores', () => {
    const w = mountIt()
    expect(q('[data-test=phase]')).toHaveLength(3)
    expect(q('[data-test=phase-badge]').map((e) => e.textContent)).toEqual(['1 de 2 críticas', 'Folga de 4 dias úteis', 'Folga de 7 dias úteis'])
    expect(q('[data-test=kpi-phases]')[0].textContent).toContain('1')
    expect(q('[data-test=phase-tasks]')).toHaveLength(0)
    w.unmount()
  })

  it('expande o bloco e filtra só críticas ou todas as tarefas', async () => {
    const w = mountIt()
    q('[data-test=phase-toggle]')[0].click()
    await w.vm.$nextTick()
    expect(q('[data-test=phase-task]')).toHaveLength(1)
    q('[data-test=filter-all]')[0].click()
    await w.vm.$nextTick()
    expect(q('[data-test=phase-task]')).toHaveLength(2)
    q('[data-test=expand-phases]')[0].click()
    await w.vm.$nextTick()
    expect(q('[data-test=phase-tasks]')).toHaveLength(3)
    w.unmount()
  })

  it('emite seleção da tarefa, destaque do Gantt e fechamento (botão e Esc)', async () => {
    const w = mountIt()
    q('[data-test=phase-toggle]')[0].click()
    await w.vm.$nextTick()
    q('[data-test=phase-task] button')[0].click()
    expect(w.emitted('select')?.[0]).toEqual(['t2'])
    q('[data-test=highlight-gantt]')[0].click()
    expect(w.emitted('highlight')?.[0]).toEqual([true])
    q('[data-test=critical-close]')[0].click()
    window.dispatchEvent(new KeyboardEvent('keydown', { key: 'Escape' }))
    expect(w.emitted('close')).toHaveLength(2)
    w.unmount()
  })

  it('mostra a variação contra a baseline quando existe e a mensagem de vazio', () => {
    const late = tasks.map((t) => (t.id === 't2' ? { ...t, baselineStart: '2026-10-19', baselineFinish: '2026-10-20' } : t))
    const w = mountIt({ schedule: schedule({ tasks: late, hasBaseline: true }) })
    expect(q('[data-test=kpi-variance]')[0].textContent).toBe('+2 d')
    w.unmount()
    const e = mountIt({ schedule: schedule({ tasks: [] }) })
    expect(q('[data-test=critical-empty]')).toHaveLength(1)
    e.unmount()
  })
})
