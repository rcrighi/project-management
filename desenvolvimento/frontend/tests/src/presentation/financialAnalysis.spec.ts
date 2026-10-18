import { flushPromises, mount } from '@vue/test-utils'
import { describe, expect, it, vi } from 'vitest'
import { createMemoryHistory, createRouter } from 'vue-router'
import { EMPTY_COST, type ProjectCost } from '@/domain/resources/Resource'
import type { ScheduleTask } from '@/domain/schedules/Schedule'
import CostEvolutionChart from '@/presentation/components/CostEvolutionChart.vue'
import { costEvolution } from '@/domain/resources/CostAnalysis'
import FinancialAnalysis from '@/presentation/components/FinancialAnalysis.vue'

const task = (n: number, over: Partial<ScheduleTask> = {}): ScheduleTask => ({
  id: `t${n}`, rowNumber: n, wbs: String(n), level: 1, name: `T${n}`, durationDays: 2, start: '2026-10-19', finish: '2026-10-20',
  percentComplete: 0, resourceNames: 'Ana', notes: '', isSummary: false, isMilestone: false, status: 'New', columnId: null, predecessors: [], impacts: [], plannedStart: '2026-10-19', ...over,
} as ScheduleTask)
const tasks = [task(1, { level: 0, name: 'Fase A', isSummary: true }), task(2), task(3, { start: '2026-10-21', finish: '2026-10-22' })]
const cost: ProjectCost = {
  ...EMPTY_COST, totalCost: 4000, totalHours: 40, executedCost: 1000, plannedValue: 5000, returnValue: 10000,
  tasks: [{ taskId: 't2', hours: 16, cost: 1000, executedCost: 1000 }, { taskId: 't3', hours: 24, cost: 3000, executedCost: 0 }],
  resources: [{ resourceId: 'r1', name: 'Ana', hourlyRate: 100, hours: 40, cost: 4000, executedCost: 1000 }],
}
const text = (w: ReturnType<typeof mount>, sel: string) => w.get(sel).text().replace(/\s/g, ' ')

describe('FinancialAnalysis', () => {
  const mountIt = (c = cost) => mount(FinancialAnalysis, { props: { cost: c, tasks, today: '2026-10-20' } })

  it('mostra planejado, estimado, executado, retorno, ganho e ROI', () => {
    const w = mountIt()
    expect(text(w, '[data-test=fin-planned]')).toBe('R$ 5.000,00')
    expect(text(w, '[data-test=fin-estimated]')).toBe('R$ 4.000,00')
    expect(text(w, '[data-test=fin-used]')).toBe('80% do planejado')
    expect(text(w, '[data-test=fin-executed]')).toBe('R$ 1.000,00')
    expect(text(w, '[data-test=fin-variance]')).toBe('+R$ 1.000,00')
    expect(text(w, '[data-test=fin-return]')).toBe('R$ 10.000,00')
    expect(text(w, '[data-test=fin-gain]')).toBe('+R$ 6.000,00')
    expect(text(w, '[data-test=fin-roi]')).toBe('ROI 150%')
  })

  it('tabela de ROI compara o custo estimado com o orçamento todo gasto', () => {
    const w = mountIt()
    expect(text(w, '[data-test=roi-estimated]')).toContain('+R$ 6.000,00')
    expect(text(w, '[data-test=roi-budget]')).toContain('+R$ 5.000,00')
    expect(text(w, '[data-test=fin-benefit]')).toBe('R$ 2,50')
  })

  it('desenha a curva de custo, as fases e os recursos', () => {
    const w = mountIt()
    expect(w.find('[data-test=fin-curve]').exists()).toBe(true)
    expect(w.findAll('[data-test=fin-phases] li')).toHaveLength(1)
    expect(w.findAll('[data-test=fin-resources] li')).toHaveLength(1)
    expect(w.get('[data-test=fin-planned-now]').text()).toContain('previsto até hoje')
  })

  it('estouro do orçamento e prejuízo aparecem como alerta', () => {
    const w = mountIt({ ...cost, totalCost: 12000, plannedValue: 5000 })
    expect(text(w, '[data-test=fin-variance]')).toBe('−R$ 7.000,00')
    expect(w.findAll('[data-test=fin-findings] li.is-bad')).toHaveLength(2)
  })

  it('sem valor de retorno orienta o preenchimento e esconde o ganho', () => {
    const w = mountIt({ ...cost, returnValue: 0 })
    expect(w.find('[data-test=fin-gain]').exists()).toBe(false)
    expect(w.get('[data-test=roi-empty]').text()).toContain('Informe o valor de retorno')
  })
})

describe('FinancialAnalysis — composição do custo', () => {
  it('sem outros custos incentiva cadastrá-los', () => {
    const w = mount(FinancialAnalysis, { props: { cost, tasks, today: '2026-10-20' } })
    expect(w.get('[data-test=comp-empty]').text()).toContain('Só a mão de obra')
    expect(w.get('[data-test=manage-expenses]').text()).toBe('Adicionar outros custos')
  })

  it('com outros custos mostra Capex × Opex e fixos × variáveis e abre o gerenciamento', async () => {
    const withOther = { ...cost, totalCost: 7000, laborCost: 4000, otherCost: 3000, capex: 2000, opex: 1000, fixedCost: 2000, variableCost: 1000 }
    const w = mount(FinancialAnalysis, { props: { cost: withOther, tasks, today: '2026-10-20' } })
    expect(text(w, '[data-test=comp-capex-opex]')).toContain('Capex R$ 2.000,00')
    expect(text(w, '[data-test=comp-fixed-variable]')).toContain('Variáveis R$ 1.000,00')
    await w.get('[data-test=manage-expenses]').trigger('click')
    expect(w.emitted('manage-expenses')).toHaveLength(1)
  })

  it('mostra o custo recorrente por mês e por ano quando existir', () => {
    const w = mount(FinancialAnalysis, { props: { cost: { ...cost, totalCost: 7000, laborCost: 4000, otherCost: 3000, capex: 2000, opex: 1000, fixedCost: 2000, variableCost: 1000, recurringMonthly: 250 }, tasks, today: '2026-10-20' } })
    expect(text(w, '[data-test=comp-recurring]')).toContain('R$ 250,00')
    expect(text(w, '[data-test=comp-recurring]')).toContain('R$ 3.000,00 por ano')
  })
})

describe('CostEvolutionChart', () => {
  const points = costEvolution(tasks, cost)
  const mountChart = (c = cost) => mount(CostEvolutionChart, { props: { points: costEvolution(tasks, c), today: '2026-10-20', executed: c.executedCost } })

  it('desenha as três séries: planejado, estimado e save esperado', () => {
    const w = mountChart()
    expect(w.find('[data-test=ev-planned]').exists()).toBe(true)
    expect(w.find('[data-test=ev-estimated]').exists()).toBe(true)
    expect(w.find('[data-test=ev-saving]').exists()).toBe(true)
    expect(w.text()).toContain('Save esperado')
  })

  it('omite planejado e save quando não foram informados no cadastro', () => {
    const w = mountChart({ ...cost, plannedValue: 0, returnValue: 0 })
    expect(w.find('[data-test=ev-planned]').exists()).toBe(false)
    expect(w.find('[data-test=ev-saving]').exists()).toBe(false)
    expect(w.find('[data-test=ev-estimated]').exists()).toBe(true)
  })

  it('marca o ponto de equilíbrio quando o retorno cobre o custo', () => {
    expect(mountChart().find('[data-test=ev-breakeven]').exists()).toBe(true)
    expect(mountChart({ ...cost, returnValue: 1000 }).find('[data-test=ev-breakeven]').exists()).toBe(false)
  })

  it('ao passar o mouse mostra os valores das três séries na data', async () => {
    const w = mount(CostEvolutionChart, { props: { points, today: '2026-10-20', executed: 1000 }, attachTo: document.body })
    const svg = w.get('svg').element as SVGSVGElement
    svg.getBoundingClientRect = () => ({ left: 0, top: 0, width: 760, height: 320, right: 760, bottom: 320, x: 0, y: 0, toJSON: () => ({}) })
    await w.get('svg').trigger('mousemove', { clientX: 740, clientY: 100 })
    const tip = w.get('[data-test=ev-tip]').text().replace(/\s/g, ' ')
    expect(tip).toContain('Estimado: R$ 4.000,00')
    expect(tip).toContain('Planejado: R$ 5.000,00')
    expect(tip).toContain('Save: R$ 10.000,00')
    await w.get('svg').trigger('mouseleave')
    expect(w.find('[data-test=ev-tip]').exists()).toBe(false)
    w.unmount()
  })
})

describe('Dashboard do projeto — financeiro', () => {
  const json = (b: unknown) => new Response(JSON.stringify(b), { status: 200, headers: { 'Content-Type': 'application/json' } })

  async function open(costBody: unknown) {
    vi.stubGlobal('fetch', vi.fn().mockImplementation(async (url: string) => {
      if (url.includes('/dashboard/history')) return json([])
      if (url.includes('/public')) return json({ appName: 'PM', loginType: 'Single', backgroundImageUrl: null, ssoProviders: [] })
      if (url.endsWith('/cost')) return json(costBody)
      return json({ projectId: 'p', projectName: 'Portal', start: null, finish: null, percentComplete: 0, tasks, columns: [] })
    }))
    const { default: View } = await import('@/presentation/views/ProjectDashboardView.vue')
    const router = createRouter({ history: createMemoryHistory(), routes: [{ path: '/projetos/:id/dashboard', component: View }] })
    await router.push('/projetos/p/dashboard')
    const w = mount(View, { global: { plugins: [router], stubs: { RouterLink: true } } })
    await flushPromises()
    return w
  }

  it('exibe a análise quando há valores de custo ou retorno', async () => {
    const w = await open(cost)
    expect(w.find('[data-test=finance]').exists()).toBe(true)
    vi.unstubAllGlobals()
  })

  it('o painel de saúde mostra lucro previsto junto da situação do andamento', async () => {
    const w = await open(cost)
    expect(w.find('[data-test=health-badge]').exists()).toBe(true)
    const badge = w.get('[data-test=profit-badge]')
    expect(badge.classes()).toContain('is-profit')
    expect(badge.text().replace(/\s/g, ' ')).toContain('Lucro previsto +R$ 6.000,00')
    expect(w.get('[data-test=hero]').classes()).not.toContain('hero--loss')
    vi.unstubAllGlobals()
  })

  it('mostra prejuízo previsto quando o custo estimado supera o retorno', async () => {
    const w = await open({ ...cost, totalCost: 14000, returnValue: 10000 })
    const badge = w.get('[data-test=profit-badge]')
    expect(badge.classes()).toContain('is-loss')
    expect(badge.text().replace(/\s/g, ' ')).toContain('Prejuízo previsto −R$ 4.000,00')
    expect(w.get('[data-test=hero]').classes()).toContain('hero--loss')
    vi.unstubAllGlobals()
  })

  it('sem valor de retorno não mostra lucro nem prejuízo', async () => {
    const w = await open({ ...cost, returnValue: 0 })
    expect(w.find('[data-test=profit-badge]').exists()).toBe(false)
    vi.unstubAllGlobals()
  })

  it('não exibe a análise quando não há nenhum valor', async () => {
    const w = await open(EMPTY_COST)
    expect(w.find('[data-test=finance]').exists()).toBe(false)
    vi.unstubAllGlobals()
  })
})
