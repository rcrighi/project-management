import { flushPromises, mount } from '@vue/test-utils'
import { describe, expect, it, vi } from 'vitest'
import { createMemoryHistory, createRouter } from 'vue-router'
import { addDays, todayISO } from '@/domain/schedules/dates'
import type { BoardColumnDef, ScheduleTask } from '@/domain/schedules/Schedule'
import DonutChart from '@/presentation/components/DonutChart.vue'
import EvolutionChart from '@/presentation/components/EvolutionChart.vue'
import RadialGauge from '@/presentation/components/RadialGauge.vue'

const TODAY = todayISO()
const d = (offset: number) => addDays(TODAY, offset)

const COLUMNS: BoardColumnDef[] = [
  { id: 'cn', name: 'New', color: '#b2b2b2', category: 'New', wipLimit: null, position: 0 },
  { id: 'cc', name: 'Closed', color: '#339933', category: 'Closed', wipLimit: null, position: 1 },
]

let n = 0
const task = (over: Partial<ScheduleTask> & { start: string; finish: string }): ScheduleTask => {
  n++
  return {
    id: `t${n}`, rowNumber: n, wbs: String(n), level: 1, name: `Tarefa ${n}`, durationDays: 5, percentComplete: 0, resourceNames: '', notes: '',
    isSummary: false, isMilestone: false, status: 'New', columnId: 'cn', predecessors: [], ...over,
  }
}

function scenario(): ScheduleTask[] {
  n = 0
  return [
    task({ name: 'Fase 1', level: 0, isSummary: true, start: d(-20), finish: d(10) }),
    task({ name: 'Entregue', start: d(-20), finish: d(-12), percentComplete: 100, columnId: 'cc', status: 'Closed', resourceNames: 'Ana Souza' }),
    task({ name: 'Vencida', start: d(-10), finish: d(-3), percentComplete: 40, resourceNames: 'Bruno Lima' }),
    task({ name: 'Sem começar', start: d(-2), finish: d(5), resourceNames: 'Ana Souza' }),
    task({ name: 'No ritmo', start: d(-4), finish: d(10), percentComplete: 60, resourceNames: 'Carla Dias' }),
    task({ name: 'Futura', start: d(4), finish: d(9) }),
  ]
}

const json = (b: unknown, status = 200) => new Response(JSON.stringify(b), { status, headers: { 'Content-Type': 'application/json' } })

async function open(tasks: ScheduleTask[], history: unknown[] = [], failSchedule = false) {
  const fetchMock = vi.fn().mockImplementation(async (url: string) => {
    if (url.includes('/dashboard/history')) return json(history)
    if (url.includes('/public')) return json({ appName: 'Project Management', loginType: 'Single', backgroundImageUrl: null, ssoProviders: [] })
    if (failSchedule) return json({ detail: 'Projeto não encontrado.' }, 404)
    return json({ projectId: 'p', projectName: 'Portal do Cliente', start: null, finish: null, percentComplete: 0, tasks, columns: COLUMNS })
  })
  vi.stubGlobal('fetch', fetchMock)
  const { default: ProjectDashboardView } = await import('@/presentation/views/ProjectDashboardView.vue')
  const router = createRouter({
    history: createMemoryHistory(),
    routes: [{ path: '/projetos/:id/dashboard', component: ProjectDashboardView }, { path: '/projetos/:id/:view', component: { template: '<i/>' } }, { path: '/projetos', component: { template: '<i/>' } }],
  })
  await router.push('/projetos/p/dashboard')
  const w = mount(ProjectDashboardView, { global: { plugins: [router], stubs: { RouterLink: true } } })
  await flushPromises()
  return { w, router, fetchMock }
}

describe('RadialGauge', () => {
  it('mostra o percentual arredondado e o marcador do planejado', () => {
    const w = mount(RadialGauge, { props: { value: 42.6, planned: 60, color: '#2e9e6b' } })
    expect(w.find('[data-test=gauge-value]').text()).toBe('43%')
    expect(w.find('[data-test=gauge-planned]').exists()).toBe(true)
    expect(w.find('svg').attributes('aria-label')).toContain('planejado 60%')
  })
  it('sem planejado não desenha o marcador e limita o valor a 0–100', () => {
    const w = mount(RadialGauge, { props: { value: 130, color: '#000' } })
    expect(w.find('[data-test=gauge-planned]').exists()).toBe(false)
    expect(w.find('.fill').attributes('stroke-dasharray')).toMatch(/^[\d.]+ [\d.]+$/)
  })
})

describe('DonutChart', () => {
  const segments = [
    { key: 'a', label: 'A', value: 3, color: '#111' }, { key: 'b', label: 'B', value: 0, color: '#222' }, { key: 'c', label: 'C', value: 1, color: '#333' },
  ]
  it('soma o total no centro e ignora fatias vazias', () => {
    const w = mount(DonutChart, { props: { segments } })
    expect(w.find('[data-test=donut-total]').text()).toBe('4')
    expect(w.find('[data-test=donut-a]').exists()).toBe(true)
    expect(w.find('[data-test=donut-b]').exists()).toBe(false)
    expect(w.find('svg').attributes('aria-label')).toContain('A 3')
  })
  it('sem dados mostra zero', () => {
    expect(mount(DonutChart, { props: { segments: [] } }).find('[data-test=donut-total]').text()).toBe('0')
  })
})

describe('EvolutionChart', () => {
  const planned = [{ date: '2026-10-19', value: 0 }, { date: '2026-10-21', value: 40 }, { date: '2026-10-24', value: 100 }]
  const base = { planned, today: '2026-10-21', forecastFinish: '2026-10-28', actualColor: '#2e9e6b' }

  it('desenha planejado, real, previsão e a linha de hoje', () => {
    const actual = [{ date: '2026-10-19', value: 0 }, { date: '2026-10-21', value: 30 }]
    const w = mount(EvolutionChart, { props: { ...base, actual } })
    for (const t of ['evo-planned', 'evo-actual', 'evo-forecast', 'evo-today', 'evo-last']) expect(w.find(`[data-test=${t}]`).exists(), t).toBe(true)
    expect(w.find('[data-test=evo-note]').exists()).toBe(false)
  })
  it('com um só ponto real explica que o histórico começa hoje e não desenha a linha real', () => {
    const w = mount(EvolutionChart, { props: { ...base, actual: [{ date: '2026-10-21', value: 30 }] } })
    expect(w.find('[data-test=evo-actual]').exists()).toBe(false)
    expect(w.find('[data-test=evo-note]').exists()).toBe(true)
    expect(w.find('[data-test=evo-last]').exists()).toBe(true)
  })
  it('sem previsão (ou projeto concluído) não desenha a projeção', () => {
    const actual = [{ date: '2026-10-19', value: 0 }, { date: '2026-10-21', value: 100 }]
    expect(mount(EvolutionChart, { props: { ...base, actual } }).find('[data-test=evo-forecast]').exists()).toBe(false)
    expect(mount(EvolutionChart, { props: { ...base, forecastFinish: null, actual } }).find('[data-test=evo-forecast]').exists()).toBe(false)
  })
})

describe('ProjectDashboardView', () => {
  it('mostra saúde, mensagem, indicadores e a situação das tarefas', async () => {
    const { w, fetchMock } = await open(scenario())
    expect(w.find('[data-test=project-name]').text()).toBe('Portal do Cliente')
    expect(fetchMock.mock.calls.map((c) => String(c[0]).split('/').slice(-2).join('/'))).toEqual(expect.arrayContaining(['p/schedule', 'dashboard/history']))
    expect(w.find('[data-test=health-badge]').text()).toMatch(/Atenção|Em risco|Atrasado/)
    expect(w.find('[data-test=health-message]').text().length).toBeGreaterThan(20)
    expect(w.find('[data-test=gauge-value]').exists()).toBe(true)
    expect(w.find('[data-test=planned]').text()).toMatch(/^\d+%$/)
    expect(w.find('[data-test=kpi-done] strong').text()).toBe('1')
    expect(w.find('[data-test=kpi-overdue] strong').text()).toBe('1')
    expect(w.find('[data-test=kpi-risk] strong').text()).toBe('1')
    expect(w.find('[data-test=kpi-onTrack] strong').text()).toBe('1')
    expect(w.find('[data-test=kpi-notStarted] strong').text()).toBe('1')
    expect(w.find('[data-test=donut-total]').text()).toBe('5')
    w.unmount()
    vi.unstubAllGlobals()
  })

  it('aponta a tarefa atrasada (com dias de atraso) e a tarefa em risco (com o motivo)', async () => {
    const { w } = await open(scenario())
    expect(w.find('[data-test=overdue-count]').text()).toBe('1')
    const overdue = w.find('[data-test=overdue-row]')
    expect(overdue.text()).toContain('Vencida')
    expect(overdue.text()).toContain('3 dias de atraso')
    expect(overdue.text()).toContain('Bruno Lima')

    expect(w.find('[data-test=risk-count]').text()).toBe('1')
    const risk = w.find('[data-test=risk-row]')
    expect(risk.text()).toContain('Sem começar')
    expect(risk.text()).toContain('Não iniciada')
    w.unmount()
    vi.unstubAllGlobals()
  })

  it('distribui por responsável, fase, coluna e lista as próximas entregas', async () => {
    const { w } = await open(scenario())
    const people = w.findAll('[data-test=assignee-row]').map((r) => r.text())
    expect(people.some((t) => t.includes('Ana Souza') && t.includes('2'))).toBe(true)
    expect(people.some((t) => t.includes('Sem responsável'))).toBe(true)
    expect(w.find('[data-test=phase-row]').text()).toContain('Fase 1')
    expect(w.findAll('[data-test=column-row]').map((r) => r.text().replace(/\s+/g, ' ').trim())).toEqual(['New4', 'Closed1'])
    const upcoming = w.findAll('[data-test=upcoming-row]').map((r) => r.text())
    expect(upcoming.some((t) => t.includes('Sem começar'))).toBe(true)
    expect(upcoming.some((t) => t.includes('Entregue'))).toBe(false) // concluída não é "próxima entrega"
    w.unmount()
    vi.unstubAllGlobals()
  })

  it('projeto saudável: sem atrasadas nem em risco mostra mensagens positivas', async () => {
    n = 0
    const { w } = await open([task({ start: d(-2), finish: d(20), percentComplete: 50, durationDays: 15 })])
    expect(w.find('[data-test=health-badge]').text()).toBe('Saudável')
    expect(w.find('[data-test=overdue-none]').exists()).toBe(true)
    expect(w.find('[data-test=risk-none]').exists()).toBe(true)
    w.unmount()
    vi.unstubAllGlobals()
  })

  it('usa o histórico gravado na linha de evolução real', async () => {
    const history = [{ date: d(-3), percentComplete: 10, totalTasks: 5, doneTasks: 0 }, { date: d(-1), percentComplete: 25, totalTasks: 5, doneTasks: 1 }]
    const { w } = await open(scenario(), history)
    expect(w.find('[data-test=evo-actual]').exists()).toBe(true)
    expect(w.find('[data-test=evo-note]').exists()).toBe(false)
    w.unmount()
    vi.unstubAllGlobals()
  })

  it('projeto sem tarefas mostra o estado vazio com atalho para o cronograma', async () => {
    const { w, router } = await open([])
    expect(w.find('[data-test=empty]').exists()).toBe(true)
    expect(w.find('[data-test=hero]').exists()).toBe(false)
    await w.find('[data-test=empty-schedule]').trigger('click')
    await flushPromises()
    expect(router.currentRoute.value.path).toBe('/projetos/p/cronograma')
    w.unmount()
    vi.unstubAllGlobals()
  })

  it('navega entre Board, Cronograma e Projetos e atualiza os dados', async () => {
    const { w, router, fetchMock } = await open(scenario())
    await w.find('[data-test=to-board]').trigger('click')
    await flushPromises()
    expect(router.currentRoute.value.path).toBe('/projetos/p/board')
    await router.push('/projetos/p/dashboard')

    const calls = fetchMock.mock.calls.length
    await w.find('[data-test=refresh]').trigger('click')
    await flushPromises()
    expect(fetchMock.mock.calls.length).toBeGreaterThan(calls)
    expect(w.find('[data-test=stamp]').exists()).toBe(true)
    w.unmount()
    vi.unstubAllGlobals()
  })

  it('mostra erro quando o projeto não é encontrado', async () => {
    const { w } = await open([], [], true)
    expect(w.find('[data-test=error]').text()).toBe('Projeto não encontrado.')
    w.unmount()
    vi.unstubAllGlobals()
  })
})
