import { describe, expect, it } from 'vitest'
import { analyzeInvestment, breakEvenDate, profitOutlook, costByPhase, costEvolution, costByResource, costCurve, financialFindings, plannedCostUntil } from '@/domain/resources/CostAnalysis'
import { EMPTY_COST, type ProjectCost } from '@/domain/resources/Resource'
import type { ScheduleTask } from '@/domain/schedules/Schedule'

const task = (n: number, over: Partial<ScheduleTask> = {}): ScheduleTask => ({
  id: `t${n}`, rowNumber: n, wbs: String(n), level: 1, name: `T${n}`, durationDays: 2, start: '2026-10-19', finish: '2026-10-20',
  percentComplete: 0, resourceNames: 'Ana', notes: '', isSummary: false, isMilestone: false, status: 'New', columnId: null, predecessors: [], impacts: [], plannedStart: '2026-10-19', ...over,
} as ScheduleTask)

// Fase A (resumo) com t2 (1.000) e t3 (3.000); fase B é tarefa folha (500)
const tasks = [
  task(1, { level: 0, name: 'Fase A', isSummary: true, start: '2026-10-19', finish: '2026-10-23' }),
  task(2, { start: '2026-10-19', finish: '2026-10-20' }),
  task(3, { start: '2026-10-21', finish: '2026-10-23' }),
  task(4, { level: 0, name: 'Fase B', start: '2026-10-26', finish: '2026-10-26', durationDays: 1 }),
]
const cost: ProjectCost = {
  ...EMPTY_COST, totalCost: 4500, executedCost: 1000, plannedValue: 5000, returnValue: 9000,
  tasks: [{ taskId: 't2', hours: 16, cost: 1000, executedCost: 1000 }, { taskId: 't3', hours: 24, cost: 3000, executedCost: 0 }, { taskId: 't4', hours: 8, cost: 500, executedCost: 0 }],
  resources: [{ resourceId: 'r1', name: 'Ana', hourlyRate: 100, hours: 48, cost: 4500, executedCost: 1000 }],
}

describe('custo por fase e recurso', () => {
  it('agrupa o custo das tarefas sob a fase de primeiro nível', () => {
    const phases = costByPhase(tasks, cost)
    expect(phases.map((p) => [p.label, p.cost])).toEqual([['Fase A', 4000], ['Fase B', 500]])
    expect(Math.round(phases[0].share)).toBe(89)
  })
  it('lista o custo por recurso', () => {
    expect(costByResource(cost)).toMatchObject([{ label: 'Ana', cost: 4500, share: 100 }])
  })
})

describe('curva de custo', () => {
  const curve = costCurve(tasks, cost)
  it('acumula o custo distribuído pelos dias úteis das tarefas', () => {
    expect(curve[0].value).toBe(0)
    expect(curve.at(-1)!.value).toBe(4500)
  })
  it('custo previsto até uma data', () => {
    expect(plannedCostUntil(curve, '2026-10-18')).toBe(0)
    expect(plannedCostUntil(curve, '2026-10-20')).toBe(1000)
    expect(plannedCostUntil(curve, '2026-12-01')).toBe(4500)
  })
  it('sem custo não há curva', () => expect(costCurve(tasks, EMPTY_COST)).toEqual([]))
})

describe('analyzeInvestment', () => {
  it('calcula ganho, ROI, relação benefício/custo e cenário no orçamento cheio', () => {
    const i = analyzeInvestment(cost)
    expect(i.gain).toBe(4500)
    expect(i.roiPercent).toBe(100)
    expect(i.benefitCost).toBe(2)
    expect(i.marginPercent).toBe(50)
    expect(i.gainAtBudget).toBe(4000)
    expect(i.roiAtBudgetPercent).toBe(80)
    expect(i.variance).toBe(500)
    expect(i.budgetUsedPercent).toBe(90)
    expect(i.executedPercent).toBeCloseTo(22.2, 1)
  })
  it('sem retorno ou planejado, indicadores ficam nulos', () => {
    const i = analyzeInvestment({ ...cost, returnValue: 0, plannedValue: 0 })
    expect([i.gain, i.roiPercent, i.benefitCost, i.gainAtBudget, i.variance]).toEqual([null, null, null, null, null])
  })
})

describe('financialFindings', () => {
  const tones = (c: ProjectCost, t = tasks, today = '2026-10-20') => financialFindings(c, t, today).map((f) => f.tone)

  it('orçamento estourado e prejuízo são críticos', () => {
    const f = financialFindings({ ...cost, totalCost: 6000, returnValue: 5000 }, tasks, '2026-10-20')
    expect(f.filter((x) => x.tone === 'bad')).toHaveLength(2)
  })
  it('perto do limite avisa; folga ampla é positiva', () => {
    expect(tones(cost)[0]).toBe('warn') // 90% do planejado
    expect(tones({ ...cost, plannedValue: 20000 })[0]).toBe('good')
  })
  it('pede os valores quando faltam', () => {
    const f = financialFindings({ ...cost, plannedValue: 0, returnValue: 0 }, tasks, '2026-10-20')
    expect(f.slice(0, 2).map((x) => x.tone)).toEqual(['info', 'info'])
  })
  it('avisa recurso sem valor/hora, tarefa sem recurso e execução abaixo do previsto', () => {
    const c = { ...cost, executedCost: 100, resources: [{ ...cost.resources[0], hourlyRate: 0 }] }
    const text = financialFindings(c, [...tasks, task(5, { resourceNames: '' })], '2026-10-23').map((f) => f.text).join(' | ')
    expect(text).toContain('sem valor por hora')
    expect(text).toContain('sem recurso vinculado')
    expect(text).toContain('Execução abaixo do previsto')
  })
})

describe('costEvolution', () => {
  const pts = costEvolution(tasks, cost)

  it('parte de zero e termina nos valores totais (estimado, planejado e retorno)', () => {
    expect(pts[0]).toMatchObject({ estimated: 0, planned: 0, saving: 0 })
    expect(pts.at(-1)).toMatchObject({ estimated: 4500, planned: 5000, saving: 9000 })
  })
  it('o planejado segue o ritmo do custo previsto e o save cresce em linha reta', () => {
    const mid = pts[Math.floor(pts.length / 2)]
    expect(mid.planned).toBeCloseTo((mid.estimated / 4500) * 5000, 5)
    const step = pts[1].saving
    pts.forEach((p, i) => expect(p.saving).toBeCloseTo(step * i, 5))
  })
  it('sem planejado ou retorno, as séries ficam zeradas; sem custo não há evolução', () => {
    const only = costEvolution(tasks, { ...cost, plannedValue: 0, returnValue: 0 })
    expect(only.every((p) => p.planned === 0 && p.saving === 0)).toBe(true)
    expect(costEvolution(tasks, EMPTY_COST)).toEqual([])
  })
  it('ponto de equilíbrio: quando o save acumulado alcança o custo acumulado', () => {
    expect(breakEvenDate(pts)).not.toBeNull()
    expect(breakEvenDate(costEvolution(tasks, { ...cost, returnValue: 0 }))).toBeNull()
    expect(breakEvenDate(costEvolution(tasks, { ...cost, returnValue: 1000 }))).toBeNull() // retorno menor que o custo: nunca se paga
  })
})

describe('profitOutlook', () => {
  it('lucro previsto quando o retorno supera o custo estimado', () => {
    expect(profitOutlook(cost)).toMatchObject({ kind: 'profit', amount: 4500, roiPercent: 100, overBudget: 0 })
  })
  it('prejuízo previsto quando o custo supera o retorno, e informa o estouro do orçamento', () => {
    expect(profitOutlook({ ...cost, totalCost: 12000 })).toMatchObject({ kind: 'loss', amount: -3000, overBudget: 7000 })
  })
  it('resultado neutro quando retorno e custo se igualam', () => {
    expect(profitOutlook({ ...cost, totalCost: 9000 })?.kind).toBe('breakeven')
  })
  it('sem valor de retorno não há previsão', () => {
    expect(profitOutlook({ ...cost, returnValue: 0 })).toBeNull()
  })
})

describe('custos recorrentes na análise', () => {
  it('a leitura automática informa o custo recorrente mensal e anual', () => {
    const text = financialFindings({ ...cost, recurringMonthly: 500 }, tasks, '2026-10-20').map((f) => f.text).join(' | ').replace(/\s/g, ' ')
    expect(text).toContain('R$ 500,00 por mês')
    expect(text).toContain('R$ 6.000,00 por ano')
    expect(financialFindings(cost, tasks, '2026-10-20').map((f) => f.text).join('|')).not.toContain('recorrentes')
  })
})

describe('outros custos (Capex/Opex) na análise', () => {
  const withOther: ProjectCost = {
    ...cost, totalCost: 7500, executedCost: 3000, laborCost: 4500, otherCost: 3000, otherIncurred: 2000, capex: 2000, opex: 1000, fixedCost: 2000, variableCost: 1000,
    expenses: [{ id: 'e1', name: 'Hardware', nature: 'Capex', behavior: 'Fixed', date: '2026-10-22', incurred: true, total: 2000 }, { id: 'e2', name: 'Licenças', nature: 'Opex', behavior: 'Variable', date: '2026-11-02', incurred: false, total: 1000 }],
  }

  it('a curva de custo inclui os outros custos na data em que ocorrem', () => {
    const curve = costCurve(tasks, withOther)
    expect(curve.at(-1)!.value).toBe(7500)
    expect(curve.at(-1)!.date).toBe('2026-11-02')
    expect(plannedCostUntil(curve, '2026-10-22')).toBe(5000) // 1.000 + 2/3 de 3.000 da mão de obra + 2.000 de hardware
  })
  it('a evolução (planejado × estimado × save) termina no custo total', () => {
    const ev = costEvolution(tasks, withOther)
    expect(ev.at(-1)).toMatchObject({ estimated: 7500, planned: 5000, saving: 9000 })
  })
  it('o custo por fase ganha o grupo "Outros custos"', () => {
    const phases = costByPhase(tasks, withOther)
    expect(phases.find((p) => p.key === 'other-costs')).toMatchObject({ label: 'Outros custos (Capex/Opex)', cost: 3000, executed: 2000 })
  })
  it('a leitura automática descreve a estrutura dos outros custos', () => {
    const text = financialFindings(withOther, tasks, '2026-10-20').map((f) => f.text).join(' | ')
    expect(text).toContain('Outros custos somam')
    expect(text).toContain('Capex')
    expect(text).toContain('variáveis')
  })
})
