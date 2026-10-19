import { flushPromises, mount } from '@vue/test-utils'
import { describe, expect, it, vi } from 'vitest'
import { createMemoryHistory, createRouter } from 'vue-router'
import type { ProjectCalendar } from '@/domain/calendars/ProjectCalendar'

const json = (b: unknown, status = 200) => new Response(JSON.stringify(b), { status, headers: { 'Content-Type': 'application/json' } })
const baseCal: ProjectCalendar = { id: 'b1', name: 'Calendário padrão', kind: 'Base', workDays: [1, 2, 3, 4, 5], isDefault: true, baseCalendarId: null, resourceId: null, followers: 0, events: [] }

describe('ResourcesView · calendários', () => {
  async function open(calendars: ProjectCalendar[]) {
    const state = [...calendars]
    const calls: { method: string; url: string; body?: unknown }[] = []
    vi.stubGlobal('fetch', vi.fn().mockImplementation(async (url: string, init?: RequestInit) => {
      if (url.includes('/api/alerts')) return json({ items: [], overdue: 0, dueSoon: 0, stale: 0, dueSoonDays: 3, staleDays: 7 })
      if (url.includes('/api/me/')) return json([])
      if (url.includes('/public')) return json({ appName: 'Project Management', loginType: 'Single', backgroundImageUrl: null, ssoProviders: [] })
      const method = init?.method ?? 'GET'
      if (url.endsWith('/resources') && method === 'GET') return json([{ id: 'r1', name: 'Ana Souza', role: 'Dev', hourlyRate: 100 }])
      if (url.endsWith('/schedule')) return json({ projectId: 'p1', projectName: 'P', tasks: [] })
      if (url.endsWith('/calendars') && method === 'GET') return json(state)
      const body = init?.body ? JSON.parse(String(init.body)) : undefined
      calls.push({ method, url, body })
      if (url.endsWith('/resources/r1/calendar')) {
        const mine: ProjectCalendar = { id: 'c1', name: 'Ana Souza', kind: 'Individual', workDays: [1, 2, 3, 4, 5], isDefault: false, baseCalendarId: body.baseCalendarId ?? 'b1', resourceId: 'r1', followers: 0, events: [] }
        state.push(mine)
        return json(mine)
      }
      if (url.endsWith('/calendars/c1/events')) {
        const mine = state.find((c) => c.id === 'c1')!
        mine.events.push({ id: 'e1', ...body })
        return json(mine, 201)
      }
      return json({}, 200)
    }))
    const { default: ResourcesView } = await import('@/presentation/views/ResourcesView.vue')
    const router = createRouter({ history: createMemoryHistory(), routes: [{ path: '/projetos/:id/recursos', component: ResourcesView }] })
    await router.push('/projetos/p1/recursos?aba=calendarios')
    const w = mount(ResourcesView, { attachTo: document.body, global: { plugins: [router], stubs: { RouterLink: true } } })
    await flushPromises()
    return { w, calls }
  }

  it('abre a aba de calendários com o calendário base padrão selecionado', async () => {
    const { w } = await open([baseCal])
    expect(w.find('[data-test=calendars-tab]').exists()).toBe(true)
    expect(w.find('[data-test=calendar-title]').text()).toContain('Calendário padrão')
    expect(w.find('[data-test=default-badge]').exists()).toBe(true)
    expect(w.findAll('[data-test=person-item]')).toHaveLength(1)
    expect(w.find('[data-test=week-bar]').text()).toContain('Seg · Ter · Qua · Qui · Sex')
    w.unmount()
  })

  it('cria o calendário individual de uma pessoa seguindo o base escolhido', async () => {
    const { w, calls } = await open([baseCal])
    await w.find('[data-test=person-item]').trigger('click')
    expect(w.find('[data-test=person-empty]').exists()).toBe(true)
    await w.find('[data-test=create-person-calendar]').trigger('click')
    await flushPromises()
    expect(calls).toEqual([{ method: 'PUT', url: '/api/projects/p1/resources/r1/calendar', body: { baseCalendarId: 'b1' } }])
    expect(w.find('[data-test=calendar-title]').text()).toContain('Ana Souza')
    expect(w.find('[data-test=follow-select]').exists()).toBe(true)
    w.unmount()
  })

  it('registra férias da pessoa e mostra o dia como ausência', async () => {
    const { w, calls } = await open([baseCal])
    await w.find('[data-test=person-item]').trigger('click')
    await w.find('[data-test=create-person-calendar]').trigger('click')
    await flushPromises()
    calls.length = 0

    await w.find('[data-test=add-event]').trigger('click')
    await w.vm.$nextTick()
    const set = (sel: string, v: string) => { const el = document.querySelector<HTMLInputElement>(sel)!; el.value = v; el.dispatchEvent(new Event('input')) }
    set('[data-test=event-title]', 'Férias de fim de ano')
    set('[data-test=event-start]', '2026-12-07')
    set('[data-test=event-end]', '2026-12-11')
    document.querySelector<HTMLFormElement>('[data-test=event-modal] form')!.dispatchEvent(new Event('submit'))
    await flushPromises()

    expect(calls).toEqual([{ method: 'POST', url: '/api/projects/p1/calendars/c1/events', body: { type: 'Vacation', title: 'Férias de fim de ano', start: '2026-12-07', end: '2026-12-11' } }])
    expect(w.find('[data-test=month-title]').text()).toBe('Dezembro de 2026')
    expect(w.find('[data-test=day-2026-12-09]').attributes('data-kind')).toBe('absence')
    expect(w.find('[data-test=day-2026-12-05]').attributes('data-kind')).toBe('off')
    expect(w.findAll('[data-test=event-row]')).toHaveLength(1)
    w.unmount()
  })

  it('exclui um feriado herdado do calendário base que a pessoa segue', async () => {
    const base = { ...baseCal, events: [{ id: 'h1', type: 'Holiday' as const, title: 'Natal', start: '2026-12-25', end: '2026-12-25' }] }
    const { w, calls } = await open([base])
    await w.find('[data-test=person-item]').trigger('click')
    await w.find('[data-test=create-person-calendar]').trigger('click')
    await flushPromises()
    calls.length = 0

    expect(w.findAll('[data-test=event-row]')).toHaveLength(1)
    await w.find('[data-test=delete-event]').trigger('click')
    document.querySelector<HTMLButtonElement>('[data-test=confirm-ok]')!.click()
    await flushPromises()
    expect(calls).toEqual([{ method: 'DELETE', url: '/api/projects/p1/calendars/b1/events/h1', body: undefined }])
    w.unmount()
  })

  it('não chama a API com título e datas inválidos', async () => {
    const { w, calls } = await open([baseCal])
    await w.find('[data-test=person-item]').trigger('click')
    await w.find('[data-test=create-person-calendar]').trigger('click')
    await flushPromises()
    calls.length = 0
    await w.find('[data-test=add-event]').trigger('click')
    await w.vm.$nextTick()
    const end = document.querySelector<HTMLInputElement>('[data-test=event-end]')!
    end.value = ''; end.dispatchEvent(new Event('input'))
    document.querySelector<HTMLFormElement>('[data-test=event-modal] form')!.dispatchEvent(new Event('submit'))
    await flushPromises()
    expect(calls).toEqual([])
    expect(document.querySelector('[data-test=event-error]')?.textContent).toBe('Informe as datas inicial e final.')
    w.unmount()
  })
})
