import { flushPromises, mount, type VueWrapper } from '@vue/test-utils'
import { afterEach, describe, expect, it, vi } from 'vitest'
import { createMemoryHistory, createRouter } from 'vue-router'

interface G { id: string; name: string; description: string; active: boolean; categories: string[]; members: { name: string; email: string }[]; createdAt: string }
const json = (b: unknown, status = 200) => new Response(JSON.stringify(b), { status, headers: { 'Content-Type': 'application/json' } })
const group = (id: string, over: Partial<G> = {}): G => ({ id, name: `Grupo ${id}`, description: '', active: true, categories: ['Tasks'], members: [{ name: 'Ana', email: 'ana@x.com' }], createdAt: '', ...over })

describe('ProjectNotificationsView', () => {
  let mounted: VueWrapper | null = null
  afterEach(() => { mounted?.unmount(); mounted = null; document.body.innerHTML = ''; vi.unstubAllGlobals() })

  async function open(initial: G[], opts: { emailEnabled?: boolean; testReply?: unknown; log?: unknown[] } = {}) {
    const groups = [...initial]
    const writes: { method: string; url: string; body?: Record<string, unknown> }[] = []
    vi.stubGlobal('fetch', vi.fn().mockImplementation(async (url: string, init?: RequestInit) => {
      if (url.includes('/public')) return json({ appName: 'PM', loginType: 'Single', backgroundImageUrl: null, ssoProviders: [] })
      const method = init?.method ?? 'GET'
      if (url.endsWith('/log')) return json(opts.log ?? [])
      if (url.endsWith('/test')) { writes.push({ method, url }); return json(opts.testReply ?? { sent: true, recipients: 1, delivered: 1, failed: 0, message: 'E-mail de teste enviado para 1 signatário(s).' }) }
      if (url.includes('/notifications/groups')) {
        if (method === 'GET') return json({ groups, emailEnabled: opts.emailEnabled ?? true })
        if (method === 'DELETE') { const id = url.split('/').pop()!; groups.splice(groups.findIndex((g) => g.id === id), 1); writes.push({ method, url }); return new Response(null, { status: 204 }) }
        const body = JSON.parse(String(init?.body)) as Record<string, unknown>
        writes.push({ method, url, body })
        if (method === 'POST') { const g = group(`n${groups.length}`, body as Partial<G>); groups.push(g); return json(g, 201) }
        const id = url.split('/').pop()!
        const i = groups.findIndex((g) => g.id === id)
        groups[i] = { ...groups[i], ...(body as Partial<G>) }
        return json(groups[i])
      }
      return json({})
    }))
    const { default: View } = await import('@/presentation/views/ProjectNotificationsView.vue')
    const router = createRouter({ history: createMemoryHistory(), routes: [{ path: '/projetos/:id/notificacoes', component: View }, { path: '/projetos/:id/:v', component: { template: '<i/>' } }, { path: '/projetos', component: { template: '<i/>' } }, { path: '/configuracoes', component: { template: '<i/>' } }] })
    await router.push('/projetos/p1/notificacoes')
    const w = mount(View, { attachTo: document.body, global: { plugins: [router], stubs: { RouterLink: { template: '<a><slot /></a>' } } } })
    mounted = w
    await flushPromises()
    return { w, writes, router }
  }
  const type = (sel: string, value: string) => { const el = document.querySelector<HTMLInputElement>(sel)!; el.value = value; el.dispatchEvent(new Event('input')) }
  const click = (sel: string) => document.querySelector<HTMLElement>(sel)!.click()

  it('lista os grupos com tipos, signatários e a cobertura de cada tipo', async () => {
    const { w } = await open([
      group('1', { name: 'Diretoria', categories: ['Financial', 'Schedule'], members: [{ name: 'A', email: 'a@x.com' }, { name: 'B', email: 'b@x.com' }] }),
      group('2', { name: 'Equipe', categories: ['Tasks', 'Schedule'] }),
    ])
    const cards = w.findAll('[data-test=group-card]')
    expect(cards).toHaveLength(2)
    expect(cards[0].get('[data-test=group-title]').text()).toBe('Diretoria')
    expect(cards[0].findAll('[data-test=group-category]').map((c) => c.text())).toEqual(['Financeiro', 'Cronograma'])
    expect(cards[0].get('.pn-members-n').text()).toBe('2 signatários')
    expect(w.get('[data-test=cover-Schedule] .pn-cover-n').text()).toBe('2')
    expect(w.get('[data-test=cover-Financial] .pn-cover-n').text()).toBe('1')
    expect(w.get('[data-test=cover-Comments] .pn-cover-n').text()).toBe('0')
    expect(w.get('[data-test=uncovered]').text()).toContain('Impactos e atrasos')
    expect(w.get('[data-test=recipient-count]').text()).toBe('3 signatários ativos')
  })

  it('sem grupos mostra o convite para criar o primeiro', async () => {
    const { w } = await open([])
    expect(w.find('[data-test=empty]').exists()).toBe(true)
    expect(w.find('[data-test=uncovered]').exists()).toBe(false)
  })

  it('avisa quando o envio de e-mail do sistema está desativado e leva às configurações', async () => {
    const { w } = await open([group('1')], { emailEnabled: false })
    expect(w.get('[data-test=email-disabled]').text()).toContain('desativado')
    expect(w.find('[data-test=go-settings]').exists()).toBe(true)
    mounted?.unmount(); mounted = null
    const again = await open([group('1')], { emailEnabled: true })
    expect(again.w.find('[data-test=email-disabled]').exists()).toBe(false)
  })

  it('cria um grupo escolhendo tipos e adicionando vários signatários de uma vez', async () => {
    const { w, writes } = await open([])
    await w.get('[data-test=add-group]').trigger('click')
    await w.vm.$nextTick()
    type('[data-test=group-name]', 'Financeiro')
    click('[data-test=cat-Financial]')
    click('[data-test=cat-Resources]')
    type('[data-test=member-input]', 'cfo@x.com, Bia <bia@x.com>; lixo')
    await w.vm.$nextTick()
    click('[data-test=member-add]')
    await w.vm.$nextTick()
    expect(document.querySelector('[data-test=member-invalid]')!.textContent).toContain('lixo')
    expect(document.querySelectorAll('[data-test=member]')).toHaveLength(2)
    expect(document.querySelector('[data-test=cat-count]')!.textContent).toBe('2 de 7')

    document.querySelector<HTMLFormElement>('[data-test=group-modal] form')!.dispatchEvent(new Event('submit'))
    await flushPromises()

    expect(writes).toHaveLength(1)
    expect(writes[0].method).toBe('POST')
    expect(writes[0].body).toMatchObject({
      name: 'Financeiro', active: true, categories: ['Financial', 'Resources'],
      members: [{ name: '', email: 'cfo@x.com' }, { name: 'Bia', email: 'bia@x.com' }],
    })
    expect(w.findAll('[data-test=group-card]')).toHaveLength(1)
  })

  it('um modelo preenche tipos, nome e descrição; "Selecionar todos" marca os 7', async () => {
    const { w } = await open([])
    await w.get('[data-test=add-group]').trigger('click')
    await w.vm.$nextTick()
    click('[data-test=template-finance]')
    await w.vm.$nextTick()
    expect((document.querySelector('[data-test=group-name]') as HTMLInputElement).value).toBe('Financeiro')
    expect(document.querySelector('[data-test=cat-count]')!.textContent).toBe('2 de 7')
    click('[data-test=toggle-all]')
    await w.vm.$nextTick()
    expect(document.querySelector('[data-test=cat-count]')!.textContent).toBe('7 de 7')
  })

  it('recusa grupo sem tipo ou sem nome, sem chamar a API', async () => {
    const { w, writes } = await open([])
    await w.get('[data-test=add-group]').trigger('click')
    await w.vm.$nextTick()
    type('[data-test=group-name]', 'Sem tipos')
    document.querySelector<HTMLFormElement>('[data-test=group-modal] form')!.dispatchEvent(new Event('submit'))
    await flushPromises()
    expect(writes).toEqual([])
    expect(document.querySelector('[data-test=group-error]')!.textContent).toContain('ao menos um tipo')
  })

  it('edita um grupo existente e remove um signatário', async () => {
    const { w, writes } = await open([group('1', { name: 'Equipe', members: [{ name: 'Ana', email: 'ana@x.com' }, { name: 'Bia', email: 'bia@x.com' }] })])
    await w.get('[data-test=edit-group]').trigger('click')
    await w.vm.$nextTick()
    expect((document.querySelector('[data-test=group-name]') as HTMLInputElement).value).toBe('Equipe')
    document.querySelectorAll<HTMLElement>('[data-test=member-remove]')[0].click()
    await w.vm.$nextTick()
    document.querySelector<HTMLFormElement>('[data-test=group-modal] form')!.dispatchEvent(new Event('submit'))
    await flushPromises()
    expect(writes[0].method).toBe('PUT')
    expect(writes[0].body).toMatchObject({ members: [{ name: 'Bia', email: 'bia@x.com' }] })
  })

  it('pausa e ativa o grupo direto no cartão', async () => {
    const { w, writes } = await open([group('1')])
    await w.get('[data-test=toggle-group]').trigger('click')
    await flushPromises()
    expect(writes[0].body).toMatchObject({ active: false, name: 'Grupo 1' })
    expect(w.get('[data-test=group-card]').classes()).toContain('is-off')
  })

  it('envia e-mail de teste ao grupo e mostra o resultado; desabilita sem signatários', async () => {
    const { w, writes } = await open([group('1'), group('2', { members: [] })])
    const cards = w.findAll('[data-test=group-card]')
    expect((cards[1].get('[data-test=test-group]').element as HTMLButtonElement).disabled).toBe(true)
    expect(cards[1].find('[data-test=no-members]').exists()).toBe(true)
    await cards[0].get('[data-test=test-group]').trigger('click')
    await flushPromises()
    expect(writes[0].url).toContain('/groups/1/test')
    expect(cards[0].get('[data-test=test-result]').text()).toContain('enviado para 1')
    expect(cards[0].get('[data-test=test-result]').classes()).toContain('is-ok')
  })

  it('mostra a falha do teste', async () => {
    const { w } = await open([group('1')], { testReply: { sent: false, recipients: 1, delivered: 0, failed: 1, message: '0 enviado(s) e 1 com falha: O servidor recusou o usuário ou a senha.' } })
    await w.get('[data-test=test-group]').trigger('click')
    await flushPromises()
    expect(w.get('[data-test=test-result]').text()).toContain('recusou')
    expect(w.get('[data-test=test-result]').classes()).toContain('is-fail')
  })

  it('exclui o grupo após confirmar', async () => {
    const { w, writes } = await open([group('1')])
    await w.get('[data-test=delete-group]').trigger('click')
    click('[data-test=confirm-ok]')
    await flushPromises()
    expect(writes).toEqual([{ method: 'DELETE', url: expect.stringContaining('/groups/1') }])
    expect(w.find('[data-test=empty]').exists()).toBe(true)
  })

  it('mostra os últimos envios, com falhas destacadas', async () => {
    const { w } = await open([group('1')], { log: [
      { id: 'l1', at: '2026-10-19T10:00:00Z', category: 'Schedule', title: 'Prazos do cronograma alterados', groups: 'Diretoria', recipients: 2, sent: 2, failed: 0, error: '', isTest: false },
      { id: 'l2', at: '2026-10-19T09:00:00Z', category: 'Financial', title: 'Novo custo cadastrado: Servidor', groups: 'Financeiro', recipients: 1, sent: 0, failed: 1, error: 'recusou', isTest: true },
    ] })
    const items = w.findAll('[data-test=log-item]')
    expect(items).toHaveLength(2)
    expect(items[0].text()).toContain('2 enviado(s)')
    expect(items[1].classes()).toContain('is-fail')
    expect(items[1].text()).toContain('teste')
  })

  it('sem envios mostra o texto vazio', async () => {
    const { w } = await open([group('1')])
    expect(w.find('[data-test=log-empty]').exists()).toBe(true)
  })
})
