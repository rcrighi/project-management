import { flushPromises, mount } from '@vue/test-utils'
import { afterEach, describe, expect, it, vi } from 'vitest'
import { alertReason, alertRoute, alertTitle, hasUrgent, type Alerts, type DeadlineAlert } from '@/domain/alerts/Alert'
import { HttpAlertRepository } from '@/infrastructure/alerts/HttpAlertRepository'

const alert = (over: Partial<DeadlineAlert> = {}): DeadlineAlert => ({
  kind: 'TaskOverdue', projectId: 'p1', projectName: 'Portal', taskId: 't1', taskName: 'Entrega', finish: '2026-10-19', days: 2, ...over,
})
const payload = (items: DeadlineAlert[]): Alerts => ({
  items, overdue: items.filter((i) => i.kind === 'TaskOverdue').length, dueSoon: items.filter((i) => i.kind === 'TaskDueSoon').length,
  stale: items.filter((i) => i.kind === 'ProjectStale').length, dueSoonDays: 3, staleDays: 7,
})

describe('regras dos alertas', () => {
  it('descreve o motivo de cada tipo, com singular e plural', () => {
    expect(alertReason(alert({ days: 1 }))).toBe('Atrasada há 1 dia')
    expect(alertReason(alert({ days: 5 }))).toBe('Atrasada há 5 dias')
    expect(alertReason(alert({ kind: 'TaskDueSoon', days: 0 }))).toBe('Vence hoje')
    expect(alertReason(alert({ kind: 'TaskDueSoon', days: 1 }))).toBe('Vence amanhã')
    expect(alertReason(alert({ kind: 'TaskDueSoon', days: 3 }))).toBe('Vence em 3 dias')
    expect(alertReason(alert({ kind: 'ProjectStale', days: 7, taskId: null, taskName: null, finish: null }))).toBe('Sem atualização há 7 dias')
    expect(alertReason(alert({ kind: 'TaskNoUpdate', days: 1 }))).toBe('Sem acompanhamento há 1 dia útil')
    expect(alertReason(alert({ kind: 'TaskNoUpdate', days: 3 }))).toBe('Sem acompanhamento há 3 dias úteis')
  })

  it('atividade sem acompanhamento abre a tarefa no cronograma', () => {
    expect(alertRoute(alert({ kind: 'TaskNoUpdate' }))).toEqual({ path: '/projetos/p1/cronograma', query: { task: 't1' } })
    expect(alertTitle(alert({ kind: 'TaskNoUpdate' }))).toBe('Entrega')
  })

  it('título e destino: tarefa abre no cronograma; projeto parado abre o cronograma do projeto', () => {
    const stale = alert({ kind: 'ProjectStale', taskId: null, taskName: null, finish: null })
    expect(alertTitle(alert())).toBe('Entrega')
    expect(alertTitle(stale)).toBe('Portal')
    expect(alertRoute(alert())).toEqual({ path: '/projetos/p1/cronograma', query: { task: 't1' } })
    expect(alertRoute(stale)).toEqual({ path: '/projetos/p1/cronograma' })
  })

  it('só atrasadas e projetos parados são urgentes', () => {
    expect(hasUrgent(payload([alert({ kind: 'TaskDueSoon', days: 1 })]))).toBe(false)
    expect(hasUrgent(payload([alert()]))).toBe(true)
  })
})

describe('HttpAlertRepository', () => {
  it('monta a consulta só com o que foi informado', async () => {
    const request = vi.fn().mockResolvedValue(payload([]))
    const repo = new HttpAlertRepository({ request })
    await repo.list()
    await repo.list({ projectId: 'p1', dueSoonDays: 0, staleDays: 14 })
    expect(request).toHaveBeenNthCalledWith(1, 'GET', '/api/alerts')
    expect(request).toHaveBeenNthCalledWith(2, 'GET', '/api/alerts?projectId=p1&dueSoonDays=0&staleDays=14')
  })
})

describe('DeadlineAlertsBell', () => {
  afterEach(() => { vi.unstubAllGlobals() })
  const push = vi.fn()

  async function mountBell(reply: Alerts | 'error') {
    vi.stubGlobal('localStorage', { getItem: () => null, setItem: () => {}, removeItem: () => {} }) // o storage do jsdom no Node atual vem indefinido
    vi.doMock('vue-router', () => ({ useRouter: () => ({ push }) }))
    vi.stubGlobal('fetch', vi.fn().mockImplementation(async () =>
      reply === 'error' ? new Response('{}', { status: 500 }) : new Response(JSON.stringify(reply), { status: 200, headers: { 'Content-Type': 'application/json' } })))
    const { default: Bell } = await import('@/presentation/components/DeadlineAlertsBell.vue')
    const w = mount(Bell, { attachTo: document.body })
    await flushPromises()
    return w
  }

  it('mostra o contador, destacado quando há algo atrasado', async () => {
    const w = await mountBell(payload([alert(), alert({ kind: 'TaskDueSoon', taskId: 't2', days: 1 })]))
    expect(w.get('[data-test=alerts-count]').text()).toBe('2')
    expect(w.get('[data-test=alerts-count]').classes()).toContain('urgent')
    w.unmount()
  })

  it('lista os alertas com motivo e navega ao clicar', async () => {
    const w = await mountBell(payload([alert(), alert({ kind: 'ProjectStale', taskId: null, taskName: null, finish: null, days: 9 })]))
    await w.get('[data-test=alerts-btn]').trigger('click')
    await flushPromises()
    expect(w.get('[data-test=alerts-summary]').text()).toBe('1 atrasada(s) · 0 a vencer · 1 parado(s)')
    const reasons = w.findAll('[data-test=alerts-reason]').map((r) => r.text())
    expect(reasons).toEqual(['Atrasada há 2 dias · término 19/10/2026', 'Sem atualização há 9 dias'])

    await w.findAll('[data-test=alerts-item]')[0]!.trigger('click')
    expect(push).toHaveBeenCalledWith({ path: '/projetos/p1/cronograma', query: { task: 't1' } })
    expect(w.find('[data-test=alerts-pop]').exists()).toBe(false)
    w.unmount()
  })

  it('sem alertas, explica o critério e não mostra contador', async () => {
    const w = await mountBell(payload([]))
    expect(w.find('[data-test=alerts-count]').exists()).toBe(false)
    await w.get('[data-test=alerts-btn]').trigger('click')
    expect(w.get('[data-test=alerts-empty]').text()).toContain('3 dias')
    expect(w.get('[data-test=alerts-empty]').text()).toContain('7 dias')
    w.unmount()
  })

  it('avisa quando não consegue carregar', async () => {
    const w = await mountBell('error')
    await w.get('[data-test=alerts-btn]').trigger('click')
    await flushPromises()
    expect(w.find('[data-test=alerts-error]').exists()).toBe(true)
    w.unmount()
  })
})
