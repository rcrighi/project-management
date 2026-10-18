import { flushPromises, mount } from '@vue/test-utils'
import { afterEach, describe, expect, it, vi } from 'vitest'
import { createMemoryHistory, createRouter } from 'vue-router'

interface Item { isRecurring?: boolean; recurrence?: string | null; monthlyEquivalent?: number; id: string; name: string; nature: string; behavior: string; unitValue: number; quantity: number; unit: string; date: string; status: string; notes: string; total: number; createdAt: string }
const json = (b: unknown, status = 200) => new Response(JSON.stringify(b), { status, headers: { 'Content-Type': 'application/json' } })
const item = (id: string, over: Partial<Item> = {}): Item => ({ id, name: `Custo ${id}`, nature: 'Opex', behavior: 'Fixed', unitValue: 100, quantity: 1, unit: '', date: '2026-10-19', status: 'Planned', notes: '', total: 100, createdAt: '', isRecurring: false, recurrence: null, monthlyEquivalent: 0, ...over })
const summaryOf = (items: Item[]) => {
  const sum = (f: (i: Item) => boolean) => items.filter(f).reduce((s, i) => s + i.total, 0)
  return { total: sum(() => true), capex: sum((i) => i.nature === 'Capex'), opex: sum((i) => i.nature === 'Opex'), fixed: sum((i) => i.behavior === 'Fixed'), variable: sum((i) => i.behavior === 'Variable'), incurred: sum((i) => i.status === 'Incurred'), planned: sum((i) => i.status === 'Planned'), count: items.length, recurringMonthly: items.reduce((s, i) => s + (i.monthlyEquivalent ?? 0), 0), recurringCount: items.filter((i) => i.isRecurring).length }
}
const COST = { totalCost: 9000, totalHours: 40, executedCost: 1000, laborCost: 6000, otherCost: 3000, otherIncurred: 1000, capex: 2000, opex: 1000, fixedCost: 2000, variableCost: 1000, plannedValue: 10000, returnValue: 0, tasks: [], resources: [], unregisteredNames: [], expenses: [] }

describe('ProjectExpensesView', () => {
  afterEach(() => { document.body.innerHTML = ''; vi.unstubAllGlobals() })

  async function open(initial: Item[]) {
    const items = [...initial]
    const writes: { method: string; url: string; body?: Record<string, unknown> }[] = []
    vi.stubGlobal('fetch', vi.fn().mockImplementation(async (url: string, init?: RequestInit) => {
      if (url.includes('/public')) return json({ appName: 'PM', loginType: 'Single', backgroundImageUrl: null, ssoProviders: [] })
      if (url.endsWith('/cost')) return json(COST)
      const method = init?.method ?? 'GET'
      if (url.includes('/expenses')) {
        if (method === 'GET') return json({ items, summary: summaryOf(items) })
        if (method === 'DELETE') { const id = url.split('/').pop()!; items.splice(items.findIndex((i) => i.id === id), 1); writes.push({ method, url }); return new Response(null, { status: 204 }) }
        const body = JSON.parse(String(init?.body)) as Record<string, unknown>
        writes.push({ method, url, body })
        const total = Number(body.unitValue) * Number(body.quantity)
        if (method === 'POST') { const created = item(`n${items.length}`, { ...(body as Partial<Item>), total }); items.push(created); return json(created, 201) }
        const id = url.split('/').pop()!
        const i = items.findIndex((x) => x.id === id)
        items[i] = { ...items[i], ...(body as Partial<Item>), total }
        return json(items[i])
      }
      return json({})
    }))
    const { default: View } = await import('@/presentation/views/ProjectExpensesView.vue')
    const router = createRouter({ history: createMemoryHistory(), routes: [{ path: '/projetos/:id/custos', component: View }, { path: '/projetos/:id/:v', component: { template: '<i/>' } }, { path: '/projetos', component: { template: '<i/>' } }] })
    await router.push('/projetos/p1/custos')
    const w = mount(View, { attachTo: document.body, global: { plugins: [router], stubs: { RouterLink: true } } })
    await flushPromises()
    return { w, writes, router }
  }
  const text = (w: ReturnType<typeof mount>, sel: string) => w.get(sel).text().replace(/\s/g, ' ')
  const type = (sel: string, value: string) => { const el = document.querySelector<HTMLInputElement>(sel)!; el.value = value; el.dispatchEvent(new Event('input')) }

  const data = () => [
    item('1', { name: 'Hardware', nature: 'Capex', behavior: 'Fixed', unitValue: 2000, total: 2000, status: 'Incurred' }),
    item('2', { name: 'Licenças do banco', nature: 'Opex', behavior: 'Variable', unitValue: 100, quantity: 10, unit: 'licenças', total: 1000 }),
  ]

  it('mostra o resumo por tipo, comportamento e situação, e o custo do projeto', async () => {
    const { w } = await open(data())
    expect(text(w, '[data-test=sum-total]')).toBe('R$ 3.000,00')
    expect(text(w, '[data-test=sum-capex]')).toBe('R$ 2.000,00')
    expect(text(w, '[data-test=sum-opex]')).toBe('R$ 1.000,00')
    expect(text(w, '[data-test=sum-fixed]')).toBe('R$ 2.000,00')
    expect(text(w, '[data-test=sum-variable]')).toBe('R$ 1.000,00')
    expect(text(w, '[data-test=sum-incurred]')).toBe('R$ 2.000,00')
    expect(text(w, '[data-test=sum-planned]')).toBe('R$ 1.000,00')
    expect(text(w, '[data-test=project-cost]')).toContain('R$ 9.000,00')
    expect(text(w, '[data-test=project-cost]')).toContain('90% do valor planejado')
    w.unmount()
  })

  const recurringData = () => [
    item('1', { name: 'Hardware', nature: 'Capex', unitValue: 2000, total: 2000 }),
    item('2', { name: 'Nuvem', behavior: 'Variable', unitValue: 300, quantity: 1, unit: 'ambiente', total: 300, isRecurring: true, recurrence: 'Monthly', monthlyEquivalent: 300 }),
    item('3', { name: 'Suporte', behavior: 'Variable', unitValue: 1200, quantity: 1, total: 1200, isRecurring: true, recurrence: 'Annual', monthlyEquivalent: 100 }),
  ]

  it('mostra o custo recorrente por mês e por ano, e o selo de recorrência em cada linha', async () => {
    const { w } = await open(recurringData())
    expect(text(w, '[data-test=sum-recurring-month]')).toContain('R$ 400,00')
    expect(text(w, '[data-test=sum-recurring-year]')).toBe('R$ 4.800,00')
    const rows = w.findAll('[data-test=expense-row]')
    expect(rows[0].find('[data-test=tag-recurrence]').exists()).toBe(false)
    expect(rows[1].get('[data-test=tag-recurrence]').text()).toContain('Mensal')
    expect(rows[2].get('[data-test=tag-recurrence]').text()).toContain('Anual')
    expect(rows[2].get('[data-test=row-monthly]').text().replace(/\s/g, ' ')).toBe('≈ R$ 100,00/mês')
    w.unmount()
  })

  it('filtra só os recorrentes', async () => {
    const { w } = await open(recurringData())
    await w.get('[data-test=f-recurrence-recurring]').trigger('click')
    expect(w.findAll('[data-test=expense-row]')).toHaveLength(2)
    await w.get('[data-test=f-recurrence-once]').trigger('click')
    expect(w.findAll('[data-test=expense-row]')).toHaveLength(1)
    w.unmount()
  })

  it('cadastra custo variável recorrente trimestral e mostra o equivalente mensal', async () => {
    const { w, writes } = await open([])
    await w.get('[data-test=add-expense]').trigger('click')
    await w.vm.$nextTick()
    expect(document.querySelector('[data-test=recurring-box]')).toBeNull() // fixo não tem recorrência
    document.querySelector<HTMLButtonElement>('[data-test=behavior-Variable]')!.click()
    await w.vm.$nextTick()
    type('[data-test=expense-name]', 'Licenças')
    type('[data-test=expense-value]', '100')
    type('[data-test=expense-quantity]', '12')
    const toggle = document.querySelector<HTMLInputElement>('[data-test=expense-recurring]')!
    toggle.checked = true
    toggle.dispatchEvent(new Event('change'))
    await w.vm.$nextTick()
    document.querySelector<HTMLButtonElement>('[data-test=recurrence-Quarterly]')!.click()
    await w.vm.$nextTick()
    expect(document.querySelector('[data-test=monthly-hint]')!.textContent!.replace(/\s/g, ' ')).toContain('R$ 400,00 por mês')

    document.querySelector<HTMLFormElement>('[data-test=expense-modal] form')!.dispatchEvent(new Event('submit'))
    await flushPromises()

    expect(writes[0].body).toMatchObject({ name: 'Licenças', behavior: 'Variable', unitValue: 100, quantity: 12, isRecurring: true, recurrence: 'Quarterly' })
    w.unmount()
  })

  it('lista os custos com tipo, comportamento e a conta do variável', async () => {
    const { w } = await open(data())
    const rows = w.findAll('[data-test=expense-row]')
    expect(rows).toHaveLength(2)
    expect(rows[0].get('[data-test=tag-nature]').text()).toBe('Capex')
    expect(rows[1].get('[data-test=tag-behavior]').text()).toBe('Variável')
    expect(rows[1].get('[data-test=formula]').text().replace(/\s/g, ' ')).toBe('10 licenças × R$ 100,00')
    expect(rows[1].get('[data-test=row-total]').text().replace(/\s/g, ' ')).toBe('R$ 1.000,00')
    w.unmount()
  })

  it('sem custos mostra o estado vazio com o botão de adicionar', async () => {
    const { w } = await open([])
    expect(w.find('[data-test=empty]').exists()).toBe(true)
    expect(w.find('[data-test=toolbar]').exists()).toBe(false)
    w.unmount()
  })

  it('filtra por tipo e por busca, com o total filtrado', async () => {
    const { w } = await open(data())
    await w.get('[data-test=f-nature-Opex]').trigger('click')
    expect(w.findAll('[data-test=expense-row]')).toHaveLength(1)
    expect(text(w, '[data-test=filter-total]')).toContain('1 de 2 custos')
    await w.get('[data-test=expense-search]').setValue('inexistente')
    expect(w.find('[data-test=no-match]').exists()).toBe(true)
    w.unmount()
  })

  it('cadastra custo variável: total ao vivo e envio com a quantidade', async () => {
    const { w, writes } = await open([])
    await w.get('[data-test=add-expense]').trigger('click')
    await w.vm.$nextTick()
    document.querySelector<HTMLButtonElement>('[data-test=behavior-Variable]')!.click()
    document.querySelector<HTMLButtonElement>('[data-test=nature-Capex]')!.click()
    await w.vm.$nextTick()
    type('[data-test=expense-name]', 'Notebooks')
    type('[data-test=expense-value]', '4.500,00')
    type('[data-test=expense-quantity]', '3')
    type('[data-test=expense-unit]', 'unidades')
    await w.vm.$nextTick()
    expect(document.querySelector('[data-test=expense-total]')!.textContent!.replace(/\s/g, ' ')).toBe('R$ 13.500,00')

    document.querySelector<HTMLFormElement>('[data-test=expense-modal] form')!.dispatchEvent(new Event('submit'))
    await flushPromises()

    expect(writes).toHaveLength(1)
    expect(writes[0].method).toBe('POST')
    expect(writes[0].body).toMatchObject({ name: 'Notebooks', nature: 'Capex', behavior: 'Variable', unitValue: 4500, quantity: 3, unit: 'unidades', status: 'Planned' })
    expect(w.findAll('[data-test=expense-row]')).toHaveLength(1)
    w.unmount()
  })

  it('recusa descrição vazia sem chamar a API', async () => {
    const { w, writes } = await open([])
    await w.get('[data-test=add-expense]').trigger('click')
    await w.vm.$nextTick()
    document.querySelector<HTMLFormElement>('[data-test=expense-modal] form')!.dispatchEvent(new Event('submit'))
    await flushPromises()
    expect(writes).toEqual([])
    expect(document.querySelector('[data-test=expense-error]')!.textContent).toBe('A descrição do custo é obrigatória.')
    w.unmount()
  })

  it('alterna previsto/realizado direto na lista', async () => {
    const { w, writes } = await open(data())
    await w.findAll('[data-test=toggle-status]')[1].trigger('click')
    await flushPromises()
    expect(writes[0].method).toBe('PUT')
    expect(writes[0].body).toMatchObject({ status: 'Incurred', name: 'Licenças do banco' })
    w.unmount()
  })

  it('exclui após confirmar', async () => {
    const { w, writes } = await open(data())
    await w.findAll('[data-test=delete-expense]')[0].trigger('click')
    document.querySelector<HTMLButtonElement>('[data-test=confirm-ok]')!.click()
    await flushPromises()
    expect(writes).toEqual([{ method: 'DELETE', url: expect.stringContaining('/expenses/1') }])
    expect(w.findAll('[data-test=expense-row]')).toHaveLength(1)
    w.unmount()
  })
})
