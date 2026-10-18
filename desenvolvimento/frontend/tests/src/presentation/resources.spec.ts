import { flushPromises, mount } from '@vue/test-utils'
import { describe, expect, it, vi } from 'vitest'
import { createMemoryHistory, createRouter } from 'vue-router'

const json = (b: unknown, status = 200) => new Response(JSON.stringify(b), { status, headers: { 'Content-Type': 'application/json' } })

describe('ResourcesView', () => {
  async function open(initial: { id: string; name: string; role: string; hourlyRate: number }[]) {
    const items = [...initial]
    const calls: { method: string; body?: unknown }[] = []
    vi.stubGlobal('fetch', vi.fn().mockImplementation(async (url: string, init?: RequestInit) => {
      if (url.includes('/api/alerts')) return json({ items: [], overdue: 0, dueSoon: 0, stale: 0, dueSoonDays: 3, staleDays: 7 })
      if (url.includes('/public')) return json({ appName: 'Project Management', loginType: 'Single', backgroundImageUrl: null, ssoProviders: [] })
      const method = init?.method ?? 'GET'
      if (method !== 'GET') {
        const body = JSON.parse(String(init?.body))
        calls.push({ method, body })
        if (method === 'POST') items.push({ id: `n${items.length}`, ...body })
        return json(body, method === 'POST' ? 201 : 200)
      }
      return json(items)
    }))
    const { default: ResourcesView } = await import('@/presentation/views/ResourcesView.vue')
    const router = createRouter({ history: createMemoryHistory(), routes: [{ path: '/projetos/:id/recursos', component: ResourcesView }] })
    await router.push('/projetos/p1/recursos')
    const w = mount(ResourcesView, { attachTo: document.body, global: { plugins: [router], stubs: { RouterLink: true } } })
    await flushPromises()
    return { w, calls }
  }

  it('lista os recursos com o valor por hora em reais', async () => {
    const { w } = await open([{ id: '1', name: 'Ana', role: 'Dev', hourlyRate: 120.5 }])
    expect(w.findAll('[data-test=resource-row]')).toHaveLength(1)
    expect(w.find('[data-test=resource-rate-cell]').text().replace(/\s/g, ' ')).toBe('R$ 120,50')
    w.unmount()
  })

  it('mostra o estado vazio', async () => {
    const { w } = await open([])
    expect(w.find('[data-test=empty]').text()).toBe('Nenhum recurso cadastrado.')
    w.unmount()
  })

  it('cadastra um recurso convertendo "120,50" em número', async () => {
    const { w, calls } = await open([])
    await w.find('[data-test=add-resource]').trigger('click')
    await w.vm.$nextTick()
    const name = document.querySelector<HTMLInputElement>('[data-test=resource-name]')!
    const rate = document.querySelector<HTMLInputElement>('[data-test=resource-rate]')!
    name.value = 'Bia'; name.dispatchEvent(new Event('input'))
    rate.value = '120,50'; rate.dispatchEvent(new Event('input'))
    document.querySelector<HTMLFormElement>('[data-test=resource-modal] form')!.dispatchEvent(new Event('submit'))
    await flushPromises()

    expect(calls).toEqual([{ method: 'POST', body: { name: 'Bia', role: '', hourlyRate: 120.5 } }])
    expect(w.findAll('[data-test=resource-row]')).toHaveLength(1)
    w.unmount()
  })

  it('recusa nome vazio sem chamar a API', async () => {
    const { w, calls } = await open([])
    await w.find('[data-test=add-resource]').trigger('click')
    await w.vm.$nextTick()
    document.querySelector<HTMLFormElement>('[data-test=resource-modal] form')!.dispatchEvent(new Event('submit'))
    await flushPromises()

    expect(calls).toEqual([])
    expect(document.querySelector('[data-test=resource-error]')!.textContent).toBe('O nome do recurso é obrigatório.')
    w.unmount()
  })
})
