import { describe, expect, it, vi } from 'vitest'
import { AddTaskImpact, DeleteTaskImpact, UpdateTaskImpact } from '@/application/schedules/ScheduleUseCases'
import {
  IMPACT_CATEGORIES, IMPACT_CATEGORY_LABELS, openImpacts, topSeverity, validateImpact, type TaskImpact,
} from '@/domain/impacts/Impact'
import { analyze } from '@/domain/insights/ProjectAnalytics'
import { buildCards } from '@/domain/boards/Board'
import type { Schedule, ScheduleTask } from '@/domain/schedules/Schedule'
import type { ScheduleRepository } from '@/domain/schedules/ScheduleRepository'
import { HttpScheduleRepository } from '@/infrastructure/schedules/HttpScheduleRepository'

const impact = (over: Partial<TaskImpact> = {}): TaskImpact => ({
  id: 'i1', taskId: 't1', category: 'ClientApproval', severity: 'High', description: 'Cliente não aprovou', delayDays: 3,
  resolved: false, createdAt: '2026-10-20T10:00:00Z', resolvedAt: null, createdBy: 'ana', ...over,
})

describe('validateImpact', () => {
  const ok = { category: 'Technical' as const, severity: 'Low' as const, description: '  Ambiente fora do ar ', delayDays: 2 }

  it('apara a descrição', () => expect(validateImpact(ok).description).toBe('Ambiente fora do ar'))
  it('exige descrição', () => {
    expect(() => validateImpact({ ...ok, description: '   ' })).toThrow('Descreva o impacto.')
    expect(() => validateImpact({ ...ok, description: 'x'.repeat(1001) })).toThrow('no máximo 1000')
  })
  it.each([-1, 1.5, 3651, NaN])('rejeita dias de atraso %s', (days) => {
    expect(() => validateImpact({ ...ok, delayDays: days })).toThrow('dias de atraso')
  })
  it('aceita zero dias', () => expect(validateImpact({ ...ok, delayDays: 0 }).delayDays).toBe(0))
})

describe('helpers', () => {
  it('tem um rótulo em português para cada categoria', () => {
    for (const c of IMPACT_CATEGORIES) expect(IMPACT_CATEGORY_LABELS[c].length).toBeGreaterThan(3)
    expect(IMPACT_CATEGORIES).toHaveLength(9)
  })
  it('separa os abertos e acha a maior severidade', () => {
    const list = [impact({ id: 'a', severity: 'Low' }), impact({ id: 'b', severity: 'Medium', resolved: true }), impact({ id: 'c', severity: 'Medium' })]
    expect(openImpacts(list).map((i) => i.id)).toEqual(['a', 'c'])
    expect(topSeverity(openImpacts(list))).toBe('Medium')
    expect(topSeverity([impact({ severity: 'High' }), impact({ severity: 'Low' })])).toBe('High')
    expect(topSeverity([])).toBeNull()
    expect(openImpacts(undefined)).toEqual([])
  })
})

describe('casos de uso de impacto', () => {
  const repo = () => ({ addImpact: vi.fn().mockResolvedValue({}), updateImpact: vi.fn().mockResolvedValue({}), deleteImpact: vi.fn().mockResolvedValue({}) })
  const input = { category: 'Dependency' as const, severity: 'Medium' as const, description: ' Aguardando API ', delayDays: 2 }

  it('validam antes de chamar o repositório e enviam a descrição aparada', async () => {
    const r = repo()
    await new AddTaskImpact(r as unknown as ScheduleRepository).execute('p', 't', input)
    expect(r.addImpact).toHaveBeenCalledWith('p', 't', { ...input, description: 'Aguardando API' })
    await expect(new AddTaskImpact(r as unknown as ScheduleRepository).execute('p', 't', { ...input, description: '' })).rejects.toThrow('Descreva')
    await expect(new UpdateTaskImpact(r as unknown as ScheduleRepository).execute('p', 'i', { ...input, delayDays: -1 }, false)).rejects.toThrow()
    expect(r.addImpact).toHaveBeenCalledTimes(1)
    expect(r.updateImpact).not.toHaveBeenCalled()
  })
  it('atualiza (com o flag de resolvido) e exclui', async () => {
    const r = repo()
    await new UpdateTaskImpact(r as unknown as ScheduleRepository).execute('p', 'i', input, true)
    await new DeleteTaskImpact(r as unknown as ScheduleRepository).execute('p', 'i')
    expect(r.updateImpact).toHaveBeenCalledWith('p', 'i', { ...input, description: 'Aguardando API' }, true)
    expect(r.deleteImpact).toHaveBeenCalledWith('p', 'i')
  })
})

describe('HttpScheduleRepository — impactos', () => {
  it('usa as rotas e os verbos corretos', async () => {
    const http = { request: vi.fn().mockResolvedValue({}) }
    const repo = new HttpScheduleRepository(http)
    const input = { category: 'Scope' as const, severity: 'High' as const, description: 'Mudança', delayDays: 4 }
    await repo.addImpact('p', 't', input)
    await repo.updateImpact('p', 'i', input, true)
    await repo.deleteImpact('p', 'i')
    expect(http.request.mock.calls).toEqual([
      ['POST', '/api/projects/p/schedule/tasks/t/impacts', input],
      ['PUT', '/api/projects/p/impacts/i', { ...input, resolved: true }],
      ['DELETE', '/api/projects/p/impacts/i'],
    ])
  })
})

// ---- análise e board ----
const TODAY = '2026-10-21'
let n = 0
const task = (over: Partial<ScheduleTask> & { start: string; finish: string }): ScheduleTask => {
  n++
  return {
    id: `t${n}`, rowNumber: n, wbs: String(n), level: 0, name: `Tarefa ${n}`, durationDays: 3, percentComplete: 0, resourceNames: '', notes: '',
    isSummary: false, isMilestone: false, status: 'New', columnId: 'cn', predecessors: [], impacts: [], ...over,
  }
}
const sched = (tasks: ScheduleTask[]): Schedule => ({
  projectId: 'p', projectName: 'P', start: null, finish: null, percentComplete: 0, tasks,
  columns: [{ id: 'cn', name: 'New', color: '#b2b2b2', category: 'New', wipLimit: null, position: 0 }],
})

describe('análise: motivos de atraso', () => {
  n = 0
  const a1 = task({ start: '2026-10-12', finish: '2026-10-14', impacts: [impact({ id: 'x', taskId: 't1', category: 'Dependency', delayDays: 3 }), impact({ id: 'y', taskId: 't1', category: 'ClientApproval', delayDays: 2, severity: 'Low' })] })
  const a2 = task({ start: '2026-10-12', finish: '2026-10-14', impacts: [impact({ id: 'z', taskId: 't2', category: 'Dependency', delayDays: 4 }), impact({ id: 'w', taskId: 't2', category: 'Technical', resolved: true, delayDays: 9 })] })
  const a3 = task({ start: '2026-10-12', finish: '2026-10-14' })                          // atrasada sem motivo
  const a4 = task({ start: '2026-10-12', finish: '2026-10-14', percentComplete: 100 })      // concluída: fora da conta
  const result = analyze(sched([a1, a2, a3, a4]), [], TODAY)
  const s = result.impactSummary

  it('conta abertos e resolvidos e soma só os dias dos abertos', () => {
    expect([s.open, s.resolved, s.delayDays]).toEqual([3, 1, 9])
  })
  it('agrupa por categoria, da mais frequente para a menos', () => {
    expect(s.byCategory).toEqual([
      { category: 'Dependency', open: 2, delayDays: 7 },
      { category: 'ClientApproval', open: 1, delayDays: 2 },
    ])
  })
  it('aponta as tarefas atrasadas sem nenhum impacto registrado', () => {
    expect(s.unexplainedOverdue.map((i) => i.task.id)).toEqual(['t3'])
  })
  it('cada tarefa analisada leva seus impactos', () => {
    expect(result.insights.find((i) => i.task.id === 't2')!.impacts).toHaveLength(2)
  })
  it('sem impactos o resumo fica zerado', () => {
    n = 0
    const clean = analyze(sched([task({ start: '2026-10-19', finish: '2026-10-30' })]), [], TODAY).impactSummary
    expect(clean).toMatchObject({ open: 0, resolved: 0, delayDays: 0, byCategory: [], unexplainedOverdue: [] })
  })
})

describe('board: cards com impacto', () => {
  it('conta os impactos em aberto e a maior severidade', () => {
    n = 0
    const t = task({ start: '2026-10-19', finish: '2026-10-23', impacts: [impact({ severity: 'Low' }), impact({ id: 'b', severity: 'High' }), impact({ id: 'c', severity: 'High', resolved: true })] })
    const [card] = buildCards([t])
    expect(card.openImpacts).toBe(2)
    expect(card.impactSeverity).toBe('High')
  })
  it('sem impactos (ou resolvidos) não há selo', () => {
    n = 0
    const [none] = buildCards([task({ start: '2026-10-19', finish: '2026-10-23' })])
    expect([none.openImpacts, none.impactSeverity]).toEqual([0, null])
    const [resolved] = buildCards([task({ start: '2026-10-19', finish: '2026-10-23', impacts: [impact({ resolved: true })] })])
    expect(resolved.openImpacts).toBe(0)
  })
})
